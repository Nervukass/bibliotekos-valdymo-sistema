using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    [Authorize(Roles = LibraryRoles.Client), HttpGet]
    public async Task<IActionResult> LoanHistory()
    {
        var loans = await db.Loans
            .Where(loan => loan.ClientId == UserId)
            .Include(loan => loan.BookCopy)
            .ThenInclude(copy => copy.Book)
            .OrderByDescending(loan => loan.ReturnedOn == null)
            .ThenBy(loan => loan.DueOn)
            .Select(loan => new ClientLoanViewModel
            {
                BookId = loan.BookCopy.BookId,
                BookTitle = loan.BookCopy.Book.Title,
                InventoryNumber = loan.BookCopy.InventoryNumber,
                IssuedOn = loan.IssuedOn,
                DueOn = loan.DueOn,
                ReturnedOn = loan.ReturnedOn
            })
            .ToListAsync();

        return View(loans);
    }
}
