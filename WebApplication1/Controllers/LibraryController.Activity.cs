using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    private bool IsClient => HttpContext.Session.GetString(RoleSessionKey) == LibraryRoles.Client;
    private ClientAccount CurrentClient => LibraryActivityStore.Clients.Single(
        client => client.Id == (HttpContext.Session.GetInt32("LibraryClientId") ?? 1));

    private static LibraryBook? FindBook(int id) => Books.FirstOrDefault(book => book.Id == id);

    private static int AvailableCopies(LibraryBook book, LibraryActivity data) =>
        book.TotalCopies - data.Loans.Count(loan => loan.BookId == book.Id && loan.ReturnedOn is null);

    private static List<LibraryBook> CatalogBooks(LibraryActivity data) =>
        Books.Select(book => book with { AvailableCopies = AvailableCopies(book, data) }).ToList();

    private static IEnumerable<LoanOption> LoanOptions(IEnumerable<BookLoan> loans) =>
        from loan in loans
        join book in Books on loan.BookId equals book.Id
        join client in LibraryActivityStore.Clients on loan.ClientId equals client.Id
        orderby loan.DueOn
        select new LoanOption(loan, book, client);

    private static IEnumerable<LoanViewModel> ActiveLoanRows(LibraryActivity data) =>
        LoanOptions(data.Loans.Where(loan => loan.ReturnedOn is null)).Select(item => new LoanViewModel
        {
            Id = item.Loan.Id, Reader = item.Client.Name, ReaderInitials = item.Client.Initials,
            BookTitle = item.Book.Title, Author = item.Book.Author, DueDate = item.Loan.DueOn.ToString("yyyy-MM-dd"),
            Status = item.Loan.DueOn < LibraryActivityStore.Today ? "Pavėluota"
                : item.Loan.DueOn <= LibraryActivityStore.Today.AddDays(3) ? "Grąžinti netrukus" : "Aktyvus"
        });

    private IActionResult Result(string? error, string success, string action, object? values = null)
    {
        TempData[error is null ? "ActivitySuccess" : "ActivityError"] = error ?? success;
        return RedirectToAction(action, values);
    }

    public IActionResult SavedBooks()
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;

        var data = store.Read();
        var ids = data.SavedBooks.GetValueOrDefault(CurrentClient.Id);
        return View(CatalogBooks(data).Where(book => ids?.Contains(book.Id) == true).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveBook(int id, bool? save, bool fromSaved = false)
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;
        if (FindBook(id) is null) return NotFound();
        if (save is null || !ModelState.IsValid) return BadRequest();

        var clientId = CurrentClient.Id;
        var error = store.Update(data =>
        {
            if (save.Value && data.Restrictions.Any(item => item.ClientId == clientId))
                return "Profilis apribotas. Naujų knygų išsaugoti negalima.";

            if (!data.SavedBooks.TryGetValue(clientId, out var saved))
                data.SavedBooks[clientId] = saved = [];
            if (save.Value) saved.Add(id);
            else saved.Remove(id);
            return null;
        });
        return Result(error, save.Value ? "Knyga išsaugota." : "Knyga pašalinta iš asmeninių skaitinių.",
            fromSaved ? nameof(SavedBooks) : nameof(Book), fromSaved ? null : new { id });
    }

    [HttpGet]
    public IActionResult Review(int id)
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;
        var book = FindBook(id);
        if (book is null) return NotFound();

        var data = store.Read();
        if (data.Restrictions.Any(item => item.ClientId == CurrentClient.Id))
            return Result("Profilis apribotas. Atsiliepimo įrašyti negalima.", "", nameof(Book), new { id });

        ViewData["Review"] = data.Reviews.SingleOrDefault(item => item.BookId == id && item.ClientId == CurrentClient.Id);
        return View(book);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Review(int id, int rating, string? comment)
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;
        if (FindBook(id) is null) return NotFound();

        var text = comment?.Trim();
        if (!ModelState.IsValid || rating is < 1 or > 5 || string.IsNullOrEmpty(text) || text.Length > 1000)
            return Result("Pasirinkite įvertinimą nuo 1 iki 5 ir įrašykite iki 1000 ženklų atsiliepimą.", "", nameof(Review), new { id });

        var client = CurrentClient;
        var error = store.Update(data =>
        {
            if (data.Restrictions.Any(item => item.ClientId == client.Id))
                return "Profilis apribotas. Atsiliepimo įrašyti negalima.";

            data.Reviews.RemoveAll(item => item.BookId == id && item.ClientId == client.Id);
            data.Reviews.Add(new(id, client.Id, client.Name, rating, text));
            return null;
        });
        return Result(error, "Atsiliepimas išsaugotas.", nameof(Book), new { id });
    }

    public IActionResult LoanHistory()
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;
        return View(LoanOptions(store.Read().Loans.Where(item => item.ClientId == CurrentClient.Id)).ToList());
    }

    [HttpGet]
    public IActionResult ReturnBook(int? id)
    {
        var denied = Require(LibraryRoles.Librarian);
        if (denied is not null) return denied;

        ViewData["SelectedLoan"] = id;
        return View(LoanOptions(store.Read().Loans.Where(item => item.ReturnedOn is null)).ToList());
    }

    [HttpPost, ActionName(nameof(ReturnBook)), ValidateAntiForgeryToken]
    public IActionResult ConfirmReturn(int loanId)
    {
        var denied = Require(LibraryRoles.Librarian);
        if (denied is not null) return denied;

        var error = store.Update(data =>
        {
            var loan = data.Loans.SingleOrDefault(item => item.Id == loanId && item.ReturnedOn is null);
            if (loan is null) return "Pasirinkite aktyvų išdavimą.";
            loan.ReturnedOn = LibraryActivityStore.Today;
            return null;
        });
        return Result(error, "Knyga grąžinta. Egzempliorius dabar laisvas.", nameof(ReturnBook));
    }

    public IActionResult ClientProfiles()
    {
        var denied = Require(LibraryRoles.Administrator);
        if (denied is not null) return denied;

        var restrictions = store.Read().Restrictions;
        return View(LibraryActivityStore.Clients.Select(client =>
            new ClientStatusViewModel(client, restrictions.SingleOrDefault(item => item.ClientId == client.Id))).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RestrictClient(int clientId, bool? restrict, string? reason)
    {
        var denied = Require(LibraryRoles.Administrator);
        if (denied is not null) return denied;
        if (!LibraryActivityStore.Clients.Any(client => client.Id == clientId)) return NotFound();
        if (restrict is null || !ModelState.IsValid) return BadRequest();

        var text = reason?.Trim();
        if (restrict.Value && (string.IsNullOrEmpty(text) || text.Length > 300))
            return Result("Įrašykite apribojimo priežastį iki 300 ženklų.", "", nameof(ClientProfiles));

        var error = store.Update(data =>
        {
            data.Restrictions.RemoveAll(item => item.ClientId == clientId);
            if (restrict.Value) data.Restrictions.Add(new(clientId, text!, LibraryActivityStore.Today));
            return null;
        });
        return Result(error, restrict.Value ? "Kliento profilis apribotas." : "Profilio apribojimas atšauktas.", nameof(ClientProfiles));
    }

    [HttpGet]
    public IActionResult AssignFine()
    {
        var denied = Require(LibraryRoles.Administrator);
        return denied ?? View(LibraryActivityStore.Clients);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AssignFine(int clientId, string? amount, string? reason, DateOnly dueOn)
    {
        var denied = Require(LibraryRoles.Administrator);
        if (denied is not null) return denied;

        var text = reason?.Trim();
        var validAmount = decimal.TryParse(amount?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var euros);
        if (!ModelState.IsValid || !LibraryActivityStore.Clients.Any(client => client.Id == clientId)
            || !validAmount || euros is < 0.01m or > 1000m || euros != decimal.Round(euros, 2) || string.IsNullOrEmpty(text) || text.Length > 300
            || dueOn < LibraryActivityStore.Today)
            return Result("Pasirinkite klientą, nurodykite sumą nuo 0,01 iki 1000 EUR, priežastį ir galiojantį terminą.", "", nameof(AssignFine));

        var error = store.Update(data =>
        {
            var id = data.Fines.Count == 0 ? 1 : data.Fines.Max(item => item.Id) + 1;
            data.Fines.Add(new(id, clientId, euros, text, LibraryActivityStore.Today, dueOn));
            return null;
        });
        return Result(error, "Bauda priskirta klientui.", nameof(AssignFine));
    }

    public IActionResult Fines()
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;

        var data = store.Read();
        return View(data.Fines.Where(item => item.ClientId == CurrentClient.Id).Select(fine =>
            new FineStatusViewModel(fine, data.Payments.SingleOrDefault(item => item.FineId == fine.Id))).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult PayFine(int id)
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;
        var clientId = CurrentClient.Id;
        var error = store.Update(data =>
        {
            var fine = data.Fines.SingleOrDefault(item => item.Id == id && item.ClientId == clientId);
            if (fine is null) return "Bauda nerasta.";
            if (data.Payments.Any(item => item.FineId == id)) return "Ši bauda jau apmokėta.";

            data.Payments.Add(new(fine.Id, fine.Amount, DateTimeOffset.UtcNow, "Demonstracinis mokėjimas", "EUR"));
            return null;
        });
        return Result(error, "Apmokėjimas užregistruotas.", nameof(Fines));
    }

    [HttpGet]
    public IActionResult EditProfile()
    {
        var denied = Require(LibraryRoles.Client);

        if (denied is not null)
            return denied;

        store.Read();

        var clientId = HttpContext.Session.GetInt32("LibraryClientId") ?? 1;
        var client = LibraryActivityStore.Clients
            .Single(item => item.Id == clientId);

        return View(new ClientProfileEditViewModel
        {
            Name = client.Name,
            Email = client.Email,
            Phone = client.Phone,
            Address = client.Address
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult EditProfile(ClientProfileEditViewModel model)
    {
        var denied = Require(LibraryRoles.Client);

        if (denied is not null)
            return denied;

        if (!ModelState.IsValid)
            return View(model);

        var clientId = HttpContext.Session.GetInt32("LibraryClientId") ?? 1;

        var name = model.Name.Trim();
        var email = model.Email.Trim();
        var phone = model.Phone.Trim();
        var address = model.Address.Trim();

        var initials = string.Concat(
            name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(part => char.ToUpperInvariant(part[0])));

        var error = store.UpdateClientProfile(clientId, client =>
        {
            client.Name = name;
            client.Initials = initials;
            client.Email = email;
            client.Phone = phone;
            client.Address = address;
        });

        return Result(
            error,
            "Profilio informacija sėkmingai atnaujinta.",
            nameof(Page),
            new { id = "profile" });
    }
}
