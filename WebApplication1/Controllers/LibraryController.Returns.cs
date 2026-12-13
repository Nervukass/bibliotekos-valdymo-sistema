using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> ReturnBook(int? id)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var loans = await db.Loans
            .Include(x => x.Client)
            .Include(x => x.BookCopy).ThenInclude(x => x.Book).ThenInclude(x => x.Author)
            .Where(x => x.ReturnedOn == null)
            .OrderBy(x => x.DueOn)
            .ToListAsync();

        ViewData["SelectedLoan"] = id;
        return View(loans.Select(x => new LoanViewModel
        {
            Id = x.Id,
            Reader = x.Client.DisplayName,
            ReaderInitials = Initials(x.Client),
            BookTitle = x.BookCopy.Book.Title,
            Author = $"{x.BookCopy.Book.Author.FirstName} {x.BookCopy.Book.Author.LastName}",
            InventoryNumber = x.BookCopy.InventoryNumber,
            DueDate = x.DueOn.ToString("yyyy-MM-dd"),
            Status = x.DueOn < today ? "Pavėluota" : "Aktyvus"
        }).ToList());
    }

    [Authorize(Roles = LibraryRoles.Librarian), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmReturn(int loanId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var lockedLoanId = await db.Database
            .SqlQuery<int>($"SELECT \"Id\" AS \"Value\" FROM \"Loans\" WHERE \"Id\" = {loanId} AND \"ReturnedOn\" IS NULL FOR UPDATE")
            .SingleOrDefaultAsync();

        if (lockedLoanId == 0)
        {
            await transaction.RollbackAsync();
            TempData["ActivityError"] = "Pasirinkite aktyvų išdavimą.";
            return RedirectToAction(nameof(ReturnBook));
        }

        var loan = await db.Loans.Include(x => x.BookCopy).SingleAsync(x => x.Id == loanId);
        loan.ReturnedOn = DateOnly.FromDateTime(DateTime.Now);
        loan.BookCopy.Availability = CopyAvailability.Available;

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["ActivitySuccess"] = "Knyga grąžinta. Egzempliorius dabar laisvas.";
        return RedirectToAction(nameof(Loans));
    }
}
