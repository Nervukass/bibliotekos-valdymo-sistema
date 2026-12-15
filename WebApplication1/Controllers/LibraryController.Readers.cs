using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    [Authorize(Roles = LibraryRoles.Librarian), HttpGet]
    public async Task<IActionResult> Readers()
    {
        var clients = (await users.GetUsersInRoleAsync(LibraryRoles.Client))
            .OrderBy(client => client.LastName)
            .ThenBy(client => client.FirstName)
            .ToList();

        if (clients.Count == 0)
            return View(Array.Empty<ReaderViewModel>());

        var clientIds = clients.Select(client => client.Id).ToList();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var loanStats = await db.Loans
            .Where(loan => clientIds.Contains(loan.ClientId) && loan.ReturnedOn == null)
            .GroupBy(loan => loan.ClientId)
            .Select(group => new
            {
                ClientId = group.Key,
                ActiveLoans = group.Count(),
                OverdueLoans = group.Count(loan => loan.DueOn < today)
            })
            .ToDictionaryAsync(stats => stats.ClientId);
        var clientsWithUnpaidFines = new HashSet<string>(
            await db.Fines
                .Where(fine => clientIds.Contains(fine.ClientId) && fine.Status == FineStatus.Unpaid)
                .Select(fine => fine.ClientId)
                .Distinct()
                .ToListAsync(),
            StringComparer.Ordinal);

        var readers = clients.Select(client =>
        {
            loanStats.TryGetValue(client.Id, out var stats);
            var hasDebt = clientsWithUnpaidFines.Contains(client.Id) || stats?.OverdueLoans > 0;

            return new ReaderViewModel
            {
                Name = client.DisplayName,
                Initials = string.Concat(client.FirstName.Take(1), client.LastName.Take(1)).ToUpperInvariant(),
                Email = client.Email ?? "—",
                Phone = client.PhoneNumber ?? "—",
                ActiveLoans = stats?.ActiveLoans ?? 0,
                Status = hasDebt ? "Turi skolą" : "Aktyvus"
            };
        }).ToList();

        return View(readers);
    }
}
