using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> IssueBook()
    {
        var model = await IssueFormModel();
        return View(model);
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmIssue(IssueBookViewModel model)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var dueOn = model.DueOn ?? default;
        if (model.DueOn is null || dueOn <= today)
            ModelState.AddModelError(nameof(model.DueOn), "Grąžinimo terminas turi būti vėlesnis už išdavimo datą.");

        if (!ModelState.IsValid)
        {
            await PopulateIssueOptions(model);
            return View("IssueBook", model);
        }

        var client = await users.FindByIdAsync(model.ClientId);
        if (client is null || !await users.IsInRoleAsync(client, LibraryRoles.Client))
        {
            ModelState.AddModelError(nameof(model.ClientId), "Pasirinkite egzistuojantį klientą, turintį Client rolę.");
            await PopulateIssueOptions(model);
            return View("IssueBook", model);
        }

        if (client.IsRestricted)
        {
            ModelState.AddModelError(nameof(model.ClientId), "Pasirinktas klientas yra apribotas.");
            await PopulateIssueOptions(model);
            return View("IssueBook", model);
        }

        var copy = await db.BookCopies.Include(x => x.Book).ThenInclude(x => x.Author)
            .SingleOrDefaultAsync(x => x.Id == model.BookCopyId);
        if (copy is null)
        {
            ModelState.AddModelError(nameof(model.BookCopyId), "Pasirinktas knygos egzempliorius nerastas.");
            await PopulateIssueOptions(model);
            return View("IssueBook", model);
        }

        if (copy.Availability != CopyAvailability.Available)
        {
            ModelState.AddModelError(nameof(model.BookCopyId), "Pasirinktas egzempliorius nėra laisvas.");
            await PopulateIssueOptions(model);
            return View("IssueBook", model);
        }

        if (await db.Loans.AnyAsync(x => x.BookCopyId == copy.Id && x.ReturnedOn == null))
        {
            ModelState.AddModelError(nameof(model.BookCopyId), "Pasirinktas egzempliorius jau turi aktyvų išdavimą.");
            await PopulateIssueOptions(model);
            return View("IssueBook", model);
        }

        return View("ConfirmIssue", new IssueConfirmationViewModel
        {
            ClientId = client.Id,
            ClientName = client.DisplayName,
            ClientEmail = client.Email ?? "—",
            BookCopyId = copy.Id,
            BookTitle = copy.Book.Title,
            Author = $"{copy.Book.Author.FirstName} {copy.Book.Author.LastName}",
            InventoryNumber = copy.InventoryNumber,
            IssuedOn = today,
            DueOn = dueOn
        });
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateIssue(IssueConfirmationViewModel model)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (model.DueOn <= today)
        {
            TempData["ActivityError"] = "Grąžinimo terminas turi būti vėlesnis už išdavimo datą.";
            return RedirectToAction(nameof(IssueBook));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var lockedCopyId = await db.Database
                .SqlQuery<int>($"SELECT \"Id\" AS \"Value\" FROM \"BookCopies\" WHERE \"Id\" = {model.BookCopyId} FOR UPDATE")
                .SingleOrDefaultAsync();
            if (lockedCopyId == 0)
            {
                TempData["ActivityError"] = "Pasirinktas knygos egzempliorius nerastas.";
                return RedirectToAction(nameof(IssueBook));
            }

            var copy = await db.BookCopies.SingleAsync(x => x.Id == model.BookCopyId);
            var client = await users.FindByIdAsync(model.ClientId);
            if (client is null || !await users.IsInRoleAsync(client, LibraryRoles.Client))
            {
                TempData["ActivityError"] = "Pasirinktas klientas neegzistuoja arba neturi Client rolės.";
                return RedirectToAction(nameof(IssueBook));
            }

            if (client.IsRestricted)
            {
                TempData["ActivityError"] = "Pasirinktas klientas yra apribotas.";
                return RedirectToAction(nameof(IssueBook));
            }

            if (copy.Availability != CopyAvailability.Available)
            {
                TempData["ActivityError"] = "Pasirinktas egzempliorius jau nėra laisvas.";
                return RedirectToAction(nameof(IssueBook));
            }

            if (await db.Loans.AnyAsync(x => x.BookCopyId == copy.Id && x.ReturnedOn == null))
            {
                TempData["ActivityError"] = "Pasirinktas egzempliorius jau turi aktyvų išdavimą.";
                return RedirectToAction(nameof(IssueBook));
            }

            db.Loans.Add(new Loan
            {
                ClientId = client.Id,
                BookCopyId = copy.Id,
                LibrarianId = UserId,
                IssuedOn = today,
                DueOn = model.DueOn,
                ReturnedOn = null
            });
            copy.Availability = CopyAvailability.Loaned;

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.SerializationFailure })
        {
            await transaction.RollbackAsync();
            TempData["ActivityError"] = "Egzempliorius tuo pačiu metu buvo išduotas kitam klientui. Pasirinkite kitą egzempliorių.";
            return RedirectToAction(nameof(IssueBook));
        }

        TempData["ActivitySuccess"] = "Knyga sėkmingai išduota.";
        return RedirectToAction(nameof(Loans));
    }

    private async Task<IssueBookViewModel> IssueFormModel()
    {
        var model = new IssueBookViewModel
        {
            IssuedOn = DateOnly.FromDateTime(DateTime.Now),
            DueOn = DateOnly.FromDateTime(DateTime.Now).AddDays(14)
        };
        await PopulateIssueOptions(model);
        return model;
    }

    private async Task PopulateIssueOptions(IssueBookViewModel model)
    {
        model.IssuedOn = DateOnly.FromDateTime(DateTime.Now);
        model.Clients = (await users.GetUsersInRoleAsync(LibraryRoles.Client))
            .Where(x => !x.IsRestricted)
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .Select(x => new IssueClientOption(x.Id, x.DisplayName, x.Email ?? "—"))
            .ToList();
        model.BookCopies = await db.BookCopies
            .Where(x => x.Availability == CopyAvailability.Available)
            .Where(x => !db.Loans.Any(loan => loan.BookCopyId == x.Id && loan.ReturnedOn == null))
            .Include(x => x.Book).ThenInclude(x => x.Author)
            .OrderBy(x => x.Book.Title).ThenBy(x => x.InventoryNumber)
            .Select(x => new IssueBookCopyOption(x.Id, x.Book.Title,
                $"{x.Book.Author.FirstName} {x.Book.Author.LastName}", x.InventoryNumber))
            .ToListAsync();
    }
}
