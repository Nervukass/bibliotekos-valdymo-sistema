using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

// Bibliotekininko knygų valdymas: pridėjimas, šalinimas, būklė, išdavimo termino pratęsimas.
public partial class LibraryController
{
    // ───────────────────────── Pridėti knygą ─────────────────────────

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> AddBook()
    {
        var model = new AddBookViewModel();
        await PopulateAddBookOptions(model);
        return View(model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmAddBook(AddBookViewModel model)
    {
        await ValidateAddBook(model);
        if (!ModelState.IsValid)
        {
            await PopulateAddBookOptions(model);
            return View("AddBook", model);
        }

        ModelState.Clear();
        return View(model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnToAddBook(AddBookViewModel model)
    {
        ModelState.Clear();
        await PopulateAddBookOptions(model);
        return View("AddBook", model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBook(AddBookViewModel model)
    {
        await ValidateAddBook(model);
        if (!ModelState.IsValid)
        {
            await PopulateAddBookOptions(model);
            return View("AddBook", model);
        }

        var firstName = model.AuthorFirstName.Trim();
        var lastName = model.AuthorLastName.Trim();
        var genreName = model.Genre.Trim();
        var publisherName = model.Publisher.Trim();
        var location = model.Location.Trim();

        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var author = await db.Authors.FirstOrDefaultAsync(x =>
                    x.FirstName.ToLower() == firstName.ToLower() && x.LastName.ToLower() == lastName.ToLower())
                ?? new Author { FirstName = firstName, LastName = lastName, Country = CleanText(model.AuthorCountry) };
            var genre = await db.Genres.FirstOrDefaultAsync(x => x.Name.ToLower() == genreName.ToLower())
                ?? new Genre { Name = genreName };
            var publisher = await db.Publishers.FirstOrDefaultAsync(x => x.Name.ToLower() == publisherName.ToLower())
                ?? new Publisher { Name = publisherName };

            var book = new Book
            {
                Title = model.Title.Trim(),
                Author = author,
                Genre = genre,
                Publisher = publisher,
                Pages = model.Pages!.Value,
                Language = model.Language.Trim(),
                PublishedOn = model.PublishedOn!.Value,
                Description = CleanText(model.Description),
                Isbn = CleanText(model.Isbn),
                TranslationCount = 0
            };
            db.Books.Add(book);
            await db.SaveChangesAsync();

            var today = DateOnly.FromDateTime(DateTime.Now);
            db.BookCopies.AddRange(Enumerable.Range(1, model.Copies!.Value).Select(i => new BookCopy
            {
                BookId = book.Id,
                InventoryNumber = $"INV-{book.Id:000}-{i:00}",
                Condition = model.Condition,
                Location = location,
                AcquiredOn = today,
                Availability = CopyAvailability.Available
            }));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["ActivitySuccess"] = "Knyga sėkmingai pridėta į katalogą.";
            return RedirectToAction(nameof(Book), new { id = book.Id });
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Nepavyko išsaugoti: žanras, leidykla ar inventoriaus numeris tuo pačiu metu buvo sukurti kitur. Bandykite dar kartą.");
            await PopulateAddBookOptions(model);
            return View("AddBook", model);
        }
    }

    private async Task ValidateAddBook(AddBookViewModel model)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (model.PublishedOn is { } published && published > today)
            ModelState.AddModelError(nameof(model.PublishedOn), "Leidimo data negali būti ateityje.");

        if (!CopyLabels.Selectable.Contains(model.Condition))
            ModelState.AddModelError(nameof(model.Condition), "Pasirinkite būklę iš sąrašo.");

        var isbn = CleanText(model.Isbn);
        if (isbn is not null && await db.Books.AnyAsync(x => x.Isbn == isbn))
            ModelState.AddModelError(nameof(model.Isbn), "Knyga su tokiu ISBN jau egzistuoja.");
    }

    private async Task PopulateAddBookOptions(AddBookViewModel model)
    {
        model.Genres = await db.Genres.OrderBy(x => x.Name).Select(x => x.Name).ToListAsync();
        model.Publishers = await db.Publishers.OrderBy(x => x.Name).Select(x => x.Name).ToListAsync();
        model.Authors = await db.Authors.OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .Select(x => new AuthorOption(x.FirstName, x.LastName, x.Country)).ToListAsync();
    }

    private static string? CleanText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ───────────────────────── Pašalinti knygą ─────────────────────────

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> RemoveBook() => View(await BookCopyRows());

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> ConfirmRemoveBook(int id)
    {
        var model = await RemovalModel(id);
        if (model is null)
        {
            TempData["ActivityError"] = "Egzempliorius nerastas arba jau pašalintas.";
            return RedirectToAction(nameof(RemoveBook));
        }

        return View(model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveBookCopy(int copyId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var lockedId = await db.Database
            .SqlQuery<int>($"SELECT \"Id\" AS \"Value\" FROM \"BookCopies\" WHERE \"Id\" = {copyId} FOR UPDATE")
            .SingleOrDefaultAsync();
        if (lockedId == 0)
        {
            await transaction.RollbackAsync();
            TempData["ActivityError"] = "Egzempliorius nerastas arba jau pašalintas.";
            return RedirectToAction(nameof(RemoveBook));
        }

        var copy = await db.BookCopies.Include(x => x.Book).SingleAsync(x => x.Id == copyId);
        if (copy.Availability == CopyAvailability.Removed)
        {
            await transaction.RollbackAsync();
            TempData["ActivityError"] = "Egzempliorius jau pašalintas.";
            return RedirectToAction(nameof(RemoveBook));
        }

        if (await db.Loans.AnyAsync(x => x.BookCopyId == copyId && x.ReturnedOn == null))
        {
            await transaction.RollbackAsync();
            TempData["ActivityError"] = "Egzempliorius šiuo metu išduotas. Pašalinti galima tik jį grąžinus.";
            return RedirectToAction(nameof(RemoveBook));
        }

        var bookId = copy.BookId;
        var book = copy.Book;
        var inventoryNumber = copy.InventoryNumber;
        var hasHistory = await db.Loans.AnyAsync(x => x.BookCopyId == copyId);

        // Turintis išdavimų istoriją egzempliorius tik pažymimas kaip pašalintas, kad nedingtų istorija.
        if (hasHistory) copy.Availability = CopyAvailability.Removed;
        else db.BookCopies.Remove(copy);
        await db.SaveChangesAsync();

        var bookRemoved = false;
        if (!await db.BookCopies.AnyAsync(x => x.BookId == bookId))
        {
            db.Books.Remove(book);
            await db.SaveChangesAsync();
            bookRemoved = true;
        }

        await transaction.CommitAsync();

        TempData["ActivitySuccess"] = bookRemoved
            ? $"Egzempliorius {inventoryNumber} pašalintas. Tai buvo paskutinis egzempliorius, todėl knyga „{book.Title}“ pašalinta iš katalogo."
            : hasHistory
                ? $"Egzempliorius {inventoryNumber} nurašytas. Išdavimų istorija išsaugota."
                : $"Egzempliorius {inventoryNumber} pašalintas iš duomenų bazės.";
        return RedirectToAction(nameof(RemoveBook));
    }

    private async Task<RemoveConfirmationViewModel?> RemovalModel(int id)
    {
        var copy = await db.BookCopies.Include(x => x.Book).ThenInclude(x => x.Author)
            .SingleOrDefaultAsync(x => x.Id == id && x.Availability != CopyAvailability.Removed);
        if (copy is null) return null;

        return new RemoveConfirmationViewModel
        {
            CopyId = copy.Id,
            BookTitle = copy.Book.Title,
            Author = $"{copy.Book.Author.FirstName} {copy.Book.Author.LastName}",
            InventoryNumber = copy.InventoryNumber,
            Location = copy.Location,
            Condition = copy.Condition,
            Availability = copy.Availability,
            HasActiveLoan = await db.Loans.AnyAsync(x => x.BookCopyId == id && x.ReturnedOn == null),
            HasLoanHistory = await db.Loans.AnyAsync(x => x.BookCopyId == id),
            IsLastCopy = !await db.BookCopies.AnyAsync(x => x.BookId == copy.BookId && x.Id != id)
        };
    }

    private async Task<List<BookCopyRowViewModel>> BookCopyRows()
    {
        var copies = await db.BookCopies
            .Where(x => x.Availability != CopyAvailability.Removed)
            .Include(x => x.Book).ThenInclude(x => x.Author)
            .OrderBy(x => x.Book.Title).ThenBy(x => x.InventoryNumber)
            .ToListAsync();
        return copies.Select(x => new BookCopyRowViewModel
        {
            Id = x.Id,
            BookTitle = x.Book.Title,
            Author = $"{x.Book.Author.FirstName} {x.Book.Author.LastName}",
            InventoryNumber = x.InventoryNumber,
            Location = x.Location,
            Condition = x.Condition,
            Availability = x.Availability
        }).ToList();
    }

    // ───────────────────────── Knygų būklė ─────────────────────────

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> BookCondition() => View(await BookCopyRows());

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> AssessCondition(int id)
    {
        var copy = await FindCopyForCondition(id);
        if (copy is null)
        {
            TempData["ActivityError"] = "Egzempliorius nerastas.";
            return RedirectToAction(nameof(BookCondition));
        }

        var model = new AssessConditionViewModel();
        FillCondition(model, copy);
        return View(model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmCondition(AssessConditionViewModel model)
    {
        var copy = await FindCopyForCondition(model.CopyId);
        if (copy is null)
        {
            TempData["ActivityError"] = "Egzempliorius nerastas.";
            return RedirectToAction(nameof(BookCondition));
        }

        FillCondition(model, copy);
        if (model.NewCondition is { } chosen && !CopyLabels.Selectable.Contains(chosen))
            ModelState.AddModelError(nameof(model.NewCondition), "Pasirinkite būklę iš sąrašo.");
        else if (model.NewCondition is not null && model.NewCondition == copy.Condition)
            ModelState.AddModelError(nameof(model.NewCondition), "Pasirinkta būklė sutampa su dabartine.");
        if (!ModelState.IsValid) return View("AssessCondition", model);

        ModelState.Clear();
        return View(model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCondition(AssessConditionViewModel model)
    {
        var copy = await db.BookCopies.SingleOrDefaultAsync(x => x.Id == model.CopyId && x.Availability != CopyAvailability.Removed);
        if (copy is null || model.NewCondition is null)
        {
            TempData["ActivityError"] = "Nepavyko išsaugoti būklės. Pasirinkite egzempliorių iš naujo.";
            return RedirectToAction(nameof(BookCondition));
        }

        copy.Condition = model.NewCondition.Value;
        await db.SaveChangesAsync();

        if (CopyLabels.SuggestsRemoval(copy.Condition))
        {
            TempData["ActivitySuccess"] = $"Egzemplioriaus {copy.InventoryNumber} būklė išsaugota: {CopyLabels.Condition(copy.Condition)}.";
            return RedirectToAction(nameof(SuggestRemoval), new { id = copy.Id });
        }

        TempData["ActivitySuccess"] = $"Egzemplioriaus {copy.InventoryNumber} būklė atnaujinta: {CopyLabels.Condition(copy.Condition)}.";
        return RedirectToAction(nameof(BookCondition));
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> SuggestRemoval(int id)
    {
        var model = await RemovalModel(id);
        if (model is null) return RedirectToAction(nameof(BookCondition));
        return View(model);
    }

    private async Task<BookCopy?> FindCopyForCondition(int id) =>
        await db.BookCopies.Include(x => x.Book).ThenInclude(x => x.Author)
            .SingleOrDefaultAsync(x => x.Id == id && x.Availability != CopyAvailability.Removed);

    private static void FillCondition(AssessConditionViewModel model, BookCopy copy)
    {
        model.CopyId = copy.Id;
        model.BookTitle = copy.Book.Title;
        model.Author = $"{copy.Book.Author.FirstName} {copy.Book.Author.LastName}";
        model.InventoryNumber = copy.InventoryNumber;
        model.Location = copy.Location;
        model.CurrentCondition = copy.Condition;
    }

    // ───────────────────────── Atnaujinti knygą (pratęsti išdavimo terminą) ─────────────────────────

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> RenewBook() => View(await ActiveLoanRows());

    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> RenewLoan(int id)
    {
        var loan = await FindActiveLoan(id);
        if (loan is null)
        {
            TempData["ActivityError"] = "Pasirinkite aktyvų išdavimą.";
            return RedirectToAction(nameof(RenewBook));
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var model = new RenewLoanViewModel { NewDueOn = (loan.DueOn > today ? loan.DueOn : today).AddDays(14) };
        FillRenewal(model, loan);
        return View(model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RenewLoan(RenewLoanViewModel model)
    {
        var loan = await FindActiveLoan(model.LoanId);
        if (loan is null)
        {
            TempData["ActivityError"] = "Pasirinkite aktyvų išdavimą.";
            return RedirectToAction(nameof(RenewBook));
        }

        if (model.NewDueOn is not null && model.NewDueOn <= loan.DueOn)
            ModelState.AddModelError(nameof(model.NewDueOn), "Naujas terminas turi būti vėlesnis už dabartinį.");
        if (!ModelState.IsValid)
        {
            FillRenewal(model, loan);
            return View(model);
        }

        loan.DueOn = model.NewDueOn!.Value;
        await db.SaveChangesAsync();

        TempData["ActivitySuccess"] = $"Terminas pratęstas iki {loan.DueOn:yyyy-MM-dd}.";
        return RedirectToAction(nameof(Loans));
    }

    private async Task<Loan?> FindActiveLoan(int id) =>
        await db.Loans.Include(x => x.Client).Include(x => x.BookCopy).ThenInclude(x => x.Book)
            .SingleOrDefaultAsync(x => x.Id == id && x.ReturnedOn == null);

    private static void FillRenewal(RenewLoanViewModel model, Loan loan)
    {
        model.LoanId = loan.Id;
        model.Reader = loan.Client.DisplayName;
        model.BookTitle = loan.BookCopy.Book.Title;
        model.InventoryNumber = loan.BookCopy.InventoryNumber;
        model.CurrentDueOn = loan.DueOn;
    }

    private async Task<List<LoanViewModel>> ActiveLoanRows()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var loans = await db.Loans
            .Include(x => x.Client)
            .Include(x => x.BookCopy).ThenInclude(x => x.Book).ThenInclude(x => x.Author)
            .Where(x => x.ReturnedOn == null)
            .OrderBy(x => x.DueOn)
            .ToListAsync();
        return loans.Select(x => new LoanViewModel
        {
            Id = x.Id,
            Reader = x.Client.DisplayName,
            ReaderInitials = Initials(x.Client),
            BookTitle = x.BookCopy.Book.Title,
            Author = $"{x.BookCopy.Book.Author.FirstName} {x.BookCopy.Book.Author.LastName}",
            InventoryNumber = x.BookCopy.InventoryNumber,
            DueDate = x.DueOn.ToString("yyyy-MM-dd"),
            Status = x.DueOn < today ? "Pavėluota" : x.DueOn <= today.AddDays(3) ? "Grąžinti netrukus" : "Aktyvus"
        }).ToList();
    }
}
