using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    [Authorize(Roles = LibraryRoles.Client), HttpGet]
    public async Task<IActionResult> Messages() =>
        View(await db.Notifications.Where(x => x.RecipientId == UserId)
            .OrderByDescending(x => x.SentAt).ThenByDescending(x => x.Id)
            .ToListAsync());

    [Authorize(Roles = LibraryRoles.Client), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadMessage(int id)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(x => x.Id == id && x.RecipientId == UserId);
        if (notification is null) return NotFound();

        notification.IsRead = true;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Messages));
    }
}
