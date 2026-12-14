using System.Security.Claims;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;
namespace WebApplication1.Controllers;
[Authorize]
public partial class LibraryController(ApplicationDbContext db, UserManager<ApplicationUser> users, IConfiguration configuration) : Controller
{
 string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
 static LibraryBook Map(Book b)=>new(){Id=b.Id,Title=b.Title,Author=$"{b.Author.FirstName} {b.Author.LastName}",Genre=b.Genre.Name,Year=b.PublishedOn.Year.ToString(),Isbn=b.Isbn??"—",Shelf=b.BookCopies.FirstOrDefault(c=>c.Availability!=CopyAvailability.Removed)?.Location??"—",Description=b.Description??"",TotalCopies=b.BookCopies.Count(c=>c.Availability!=CopyAvailability.Removed),AvailableCopies=b.BookCopies.Count(c=>c.Availability==CopyAvailability.Available),CoverClass=b.CoverClass??"cover-blue"};
 async Task<List<LibraryBook>> Books()=> (await db.Books.Where(b=>b.BookCopies.Any(c=>c.Availability!=CopyAvailability.Removed)).Include(b=>b.Author).Include(b=>b.Genre).Include(b=>b.BookCopies).ToListAsync()).Select(Map).ToList();
 [AllowAnonymous] public async Task<IActionResult> Catalog()=>View(await Books());
 [AllowAnonymous] public async Task<IActionResult> Book(int id){var b=await db.Books.Include(x=>x.Author).Include(x=>x.Genre).Include(x=>x.BookCopies).SingleOrDefaultAsync(x=>x.Id==id);if(b is null||b.BookCopies.All(c=>c.Availability==CopyAvailability.Removed))return NotFound();var r=await db.BookReviews.Include(x=>x.Client).Where(x=>x.BookId==id).Select(x=>new BookReview(id,null,x.Client.DisplayName,x.Rating,x.Comment)).ToListAsync();var saved=User.Identity?.IsAuthenticated==true&&await db.ReadingListItems.AnyAsync(x=>x.ClientId==UserId&&x.BookId==id);var restricted=User.Identity?.IsAuthenticated==true&&(await users.FindByIdAsync(UserId))!.IsRestricted;return View(new BookDetailsViewModel(Map(b),Map(b).AvailableCopies,saved,restricted,r));}
 [Authorize(Roles=LibraryRoles.Client),HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> SaveBook(int id,bool save,bool fromSaved=false){var u=await users.FindByIdAsync(UserId);if(u!.IsRestricted)return Forbid();var item=await db.ReadingListItems.SingleOrDefaultAsync(x=>x.ClientId==UserId&&x.BookId==id);if(save&&item is null)db.Add(new ReadingListItem{ClientId=UserId,BookId=id,AddedAt=DateTimeOffset.UtcNow});if(!save&&item is not null)db.Remove(item);await db.SaveChangesAsync();return RedirectToAction(fromSaved?nameof(SavedBooks):nameof(Book),fromSaved?null:new{id});}
 [Authorize(Roles=LibraryRoles.Client)] public async Task<IActionResult> SavedBooks(){var ids=await db.ReadingListItems.Where(x=>x.ClientId==UserId).Select(x=>x.BookId).ToListAsync();return View((await Books()).Where(x=>ids.Contains(x.Id)).ToList());}
 [Authorize(Roles=LibraryRoles.Client)]
 public async Task<IActionResult> Fines()
 {
  var fines=await db.Fines.Where(fine=>fine.ClientId==UserId)
   .OrderByDescending(fine=>fine.AssignedOn).ThenByDescending(fine=>fine.Id)
   .Select(fine=>new ClientFineViewModel
   {
    Id=fine.Id,Amount=fine.Amount,Reason=fine.Reason,AssignedOn=fine.AssignedOn,
    DueOn=fine.DueOn,Status=fine.Status
   })
   .ToListAsync();
  return View(fines);
 }
 [Authorize(Roles=LibraryRoles.Client),HttpPost,ValidateAntiForgeryToken]
 public async Task<IActionResult> Reserve(int id)
 {
  var user=await users.FindByIdAsync(UserId);
  if(user is null) return Challenge();
  if(user.IsRestricted)
  {
   TempData["ActivityError"]="Jūsų paskyra apribota. Rezervuoti knygų negalima.";
   return RedirectToAction(nameof(Book),new{id});
  }

  await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
  var book=await db.Books.FromSqlRaw("SELECT * FROM \"Books\" WHERE \"Id\" = {0} FOR UPDATE",id).SingleOrDefaultAsync();
  if(book is null)
  {
   await transaction.RollbackAsync();
   return NotFound();
  }

  var availableCopies=await db.BookCopies.CountAsync(x=>x.BookId==id&&x.Availability==CopyAvailability.Available);
  if(availableCopies>0)
  {
   await transaction.RollbackAsync();
   TempData["ActivityError"]="Knyga šiuo metu turi laisvų egzempliorių ir gali būti išduota be rezervacijos.";
   return RedirectToAction(nameof(Book),new{id});
  }

  var alreadyReserved=await db.Reservations.AnyAsync(x=>x.ClientId==UserId&&x.BookId==id&&(x.Status==ReservationStatus.Waiting||x.Status==ReservationStatus.Ready));
  if(alreadyReserved)
  {
   await transaction.RollbackAsync();
   TempData["ActivityError"]="Šią knygą jau esate rezervavę. Antros aktyvios rezervacijos sukurti negalima.";
   return RedirectToAction(nameof(Book),new{id});
  }

  var queueNumbers=await db.Reservations
   .Where(x=>x.BookId==id&&(x.Status==ReservationStatus.Waiting||x.Status==ReservationStatus.Ready))
   .Select(x=>x.QueueNumber).ToListAsync();
  var maxQueue=queueNumbers.Count==0?0:queueNumbers.Max();
  db.Reservations.Add(new Reservation
  {
   ClientId=UserId,BookId=id,ReservedAt=DateTimeOffset.UtcNow,
   QueueNumber=maxQueue+1,Status=ReservationStatus.Waiting
  });
  await db.SaveChangesAsync();
  await transaction.CommitAsync();
  TempData["ActivitySuccess"]="Rezervacija sėkmingai sukurta.";
  return RedirectToAction(nameof(Page),new{id="my-reservations"});
 }

 [Authorize(Roles=LibraryRoles.Client),HttpPost,ValidateAntiForgeryToken]
 public async Task<IActionResult> CancelReservation(int id)
 {
  await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
  var reservation=await db.Reservations.SingleOrDefaultAsync(x=>x.Id==id);
  if(reservation is null)
  {
   await transaction.RollbackAsync();
   return NotFound();
  }
  if(reservation.ClientId!=UserId)
  {
   await transaction.RollbackAsync();
   return Forbid();
  }
  if(reservation.Status!=ReservationStatus.Waiting&&reservation.Status!=ReservationStatus.Ready)
  {
   await transaction.RollbackAsync();
   TempData["ActivityError"]="Ši rezervacija nėra aktyvi ir negali būti atšaukta.";
   return RedirectToAction(nameof(Page),new{id="my-reservations"});
  }

  await db.Books.FromSqlRaw("SELECT * FROM \"Books\" WHERE \"Id\" = {0} FOR UPDATE",reservation.BookId).SingleAsync();
  reservation.Status=ReservationStatus.Cancelled;
  var active=await db.Reservations
   .Where(x=>x.BookId==reservation.BookId&&(x.Status==ReservationStatus.Waiting||x.Status==ReservationStatus.Ready))
   .OrderBy(x=>x.ReservedAt).ThenBy(x=>x.Id).ToListAsync();
  for(var i=0;i<active.Count;i++) active[i].QueueNumber=i+1;

  await db.SaveChangesAsync();
  await transaction.CommitAsync();
  TempData["ActivitySuccess"]="Rezervacija sėkmingai atšaukta.";
  return RedirectToAction(nameof(Page),new{id="my-reservations"});
 }
 [Authorize(Roles=LibraryRoles.Client),HttpGet] public async Task<IActionResult> Review(int id)=>View((await Books()).Single(x=>x.Id==id));
 [Authorize(Roles=LibraryRoles.Client),HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Review(int id,int rating,string? comment){if(rating is<1 or>5||string.IsNullOrWhiteSpace(comment))return RedirectToAction(nameof(Review),new{id});var e=await db.BookReviews.SingleOrDefaultAsync(x=>x.ClientId==UserId&&x.BookId==id);if(e is null)db.Add(new BookReviewEntity{ClientId=UserId,BookId=id,Rating=rating,Comment=comment.Trim(),CreatedAt=DateTimeOffset.UtcNow});else{e.Rating=rating;e.Comment=comment.Trim();}await db.SaveChangesAsync();return RedirectToAction(nameof(Book),new{id});}
 [Authorize(Roles=LibraryRoles.Librarian)] public async Task<IActionResult> Dashboard(){ViewBag.TotalBooks=await db.BookCopies.CountAsync();ViewBag.ActiveLoans=await db.Loans.CountAsync(x=>x.ReturnedOn==null);ViewBag.Reservations=await db.Reservations.CountAsync(x=>x.Status==ReservationStatus.Waiting);ViewBag.OverdueLoans=0;ViewBag.RecentLoans=Array.Empty<LoanViewModel>();ViewBag.WaitingReservations=Array.Empty<ReservationViewModel>();return View();}
 [Authorize(Roles=LibraryRoles.Librarian)] public async Task<IActionResult> Loans()
 {
  var today=DateOnly.FromDateTime(DateTime.Now);
  var loans=await db.Loans.Include(x=>x.Client).Include(x=>x.BookCopy).ThenInclude(x=>x.Book).ThenInclude(x=>x.Author).Where(x=>x.ReturnedOn==null).OrderBy(x=>x.DueOn).ToListAsync();
  return View(loans.Select(x=>new LoanViewModel{Id=x.Id,Reader=x.Client.DisplayName,ReaderInitials=Initials(x.Client),BookTitle=x.BookCopy.Book.Title,Author=$"{x.BookCopy.Book.Author.FirstName} {x.BookCopy.Book.Author.LastName}",InventoryNumber=x.BookCopy.InventoryNumber,DueDate=x.DueOn.ToString("yyyy-MM-dd"),Status=x.DueOn<today?"Pavėluota":x.DueOn<=today.AddDays(3)?"Grąžinti netrukus":"Aktyvus"}).ToList());
 }
 static string Initials(ApplicationUser user)=>string.Concat(user.FirstName.Take(1),user.LastName.Take(1)).ToUpperInvariant();
 [Authorize] public async Task<IActionResult> Page(string? id)
 {
  if (User.IsInRole(LibraryRoles.Client) && id == "recommendations")
   return RedirectToAction(nameof(Recommendations));
  if (User.IsInRole(LibraryRoles.Client) && id == "my-reservations")
  {
   var reservations = await db.Reservations
    .Where(reservation => reservation.ClientId == UserId)
    .Include(reservation => reservation.Book)
    .ThenInclude(book => book.Author)
    .OrderByDescending(reservation => reservation.ReservedAt)
    .Select(reservation => new ClientReservationViewModel
    {
     Id = reservation.Id,
     BookId = reservation.BookId,
     BookTitle = reservation.Book.Title,
     Author = $"{reservation.Book.Author.FirstName} {reservation.Book.Author.LastName}",
     ReservedAt = reservation.ReservedAt,
     QueueNumber = reservation.QueueNumber,
     ExpectedIssueOn = reservation.ExpectedIssueOn,
     Status = reservation.Status
    })
    .ToListAsync();
   return View("ClientReservations", reservations);
  }
  if (User.IsInRole(LibraryRoles.Client) && id == "profile")
  {
   var user = await users.FindByIdAsync(UserId);
   if (user is null) return Challenge();
   return View("PortalPage", new PortalPageViewModel
   {
    Id = "profile", Role = LibraryRoles.Client, Section = "KLIENTO POSISTEMĖ",
    Title = "Mano profilis", Description = "Jūsų paskyros informacija.",
    Details = [("Vardas", $"{user.FirstName} {user.LastName}"), ("El. paštas", user.Email ?? "—"), ("Telefonas", user.PhoneNumber ?? "—"), ("Adresas", user.Address ?? "—")],
    Actions = [new PortalActionViewModel { Title = "Knygų katalogas", Description = "Peržiūrėkite bibliotekos knygas.", PageId = "catalog" }]
   });
  }
  if (User.IsInRole(LibraryRoles.Administrator))
   return id switch
   {
    null or "admin-dashboard" => View("PortalPage", await AdminDashboard()),
    "client-profiles" or "restrict-client" => RedirectToAction(nameof(ClientProfiles)),
    "assign-fine" => RedirectToAction(nameof(AssignFine)),
    "due-reminder" => RedirectToAction(nameof(Reminders)),
    "reservation-notice" => RedirectToAction(nameof(ReservationNotices)),
    "librarian-profiles" => RedirectToAction(nameof(Librarians)),
    "statistics" => RedirectToAction(nameof(Statistics)),
    "issue-book" => RedirectToAction(nameof(IssueBook)),
    _ => NotFound()
   };
  return Forbid();
 }
}
