using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;
namespace WebApplication1.Data;
public static class DbInitializer
{
 public static async Task InitializeAsync(IServiceProvider sp, IConfiguration c)
 {
  var db=sp.GetRequiredService<ApplicationDbContext>(); await db.Database.MigrateAsync();
  var roles=sp.GetRequiredService<RoleManager<IdentityRole>>(); var users=sp.GetRequiredService<UserManager<ApplicationUser>>();
  foreach(var role in new[]{LibraryRoles.Client,LibraryRoles.Librarian,LibraryRoles.Administrator}) if(!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));
  var email=c["SeedAdmin:Email"]; var password=c["SeedAdmin:Password"];
  if(!string.IsNullOrWhiteSpace(email)&&!string.IsNullOrWhiteSpace(password)&&await users.FindByEmailAsync(email) is null) { var admin=new ApplicationUser{UserName=email,Email=email,EmailConfirmed=true,FirstName="Sistemos",LastName="Administratorius"}; if((await users.CreateAsync(admin,password)).Succeeded) await users.AddToRoleAsync(admin,LibraryRoles.Administrator); }
  if(!await db.Books.AnyAsync()) { var g=new Genre{Name="Grožinė literatūra"}; var a=new Author{FirstName="Antoine",LastName="de Saint-Exupéry",Country="Prancūzija"}; var p=new Publisher{Name="Demo leidykla"}; var b=new Book{Title="Mažasis princas",Author=a,Genre=g,Publisher=p,Pages=96,Language="Lietuvių",PublishedOn=new DateOnly(1943,4,6),Description="Poetiška pasaka apie draugystę ir atsakomybę.",Isbn="978-609-01-3234-7",CoverClass="cover-blue"}; db.Books.Add(b); await db.SaveChangesAsync(); db.BookCopies.AddRange(Enumerable.Range(1,3).Select(i=>new BookCopy{BookId=b.Id,InventoryNumber=$"INV-{b.Id:000}-{i:00}",Condition=CopyCondition.Good,Location="C-18",AcquiredOn=DateOnly.FromDateTime(DateTime.UtcNow),Availability=CopyAvailability.Available})); await db.SaveChangesAsync(); }
 }
}
