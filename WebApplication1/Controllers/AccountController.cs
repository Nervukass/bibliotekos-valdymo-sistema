using Microsoft.AspNetCore.Authorization; using Microsoft.AspNetCore.Identity; using Microsoft.AspNetCore.Mvc; using WebApplication1.Data; using WebApplication1.Models;
namespace WebApplication1.Controllers;
public class AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, IConfiguration config) : Controller
{
 [HttpGet] public IActionResult Login(string? returnUrl)=>View(new LoginViewModel{ReturnUrl=returnUrl});
 [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Login(LoginViewModel m){if(!ModelState.IsValid)return View(m);var u=await users.FindByEmailAsync(m.Email);if(u is null||!await users.IsInRoleAsync(u,m.Role)){ModelState.AddModelError("","Neteisingi prisijungimo duomenys arba pasirinkta rolė.");return View(m);}var r=await signIn.PasswordSignInAsync(u,m.Password,false,false);if(!r.Succeeded){ModelState.AddModelError("","Neteisingas slaptažodis.");return View(m);}u.LastLoginAt=DateTimeOffset.UtcNow;await users.UpdateAsync(u);return LocalRedirect(m.ReturnUrl??(m.Role==LibraryRoles.Librarian?"/Library/Dashboard":m.Role==LibraryRoles.Administrator?"/Library/Page/admin-dashboard":"/Library/Catalog"));}
 [HttpGet] public IActionResult Register()=>View(new RegisterViewModel());
 [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Register(RegisterViewModel m){if(m.Role==LibraryRoles.Administrator)ModelState.AddModelError("Role","Administratoriaus registracija nevykdoma viešai.");if(m.Role==LibraryRoles.Librarian&&m.InvitationCode!=config["Registration:LibrarianInvitationCode"])ModelState.AddModelError("InvitationCode","Reikalingas galiojantis pakvietimo kodas.");if(!ModelState.IsValid)return View(m);var u=new ApplicationUser{UserName=m.Email,Email=m.Email,PhoneNumber=m.PhoneNumber,FirstName=m.FirstName,LastName=m.LastName,Address=m.Address};var r=await users.CreateAsync(u,m.Password);if(!r.Succeeded){foreach(var e in r.Errors)ModelState.AddModelError("",e.Description);return View(m);}await users.AddToRoleAsync(u,m.Role);await signIn.SignInAsync(u,false);return RedirectToAction("Catalog","Library");}
 [Authorize, HttpGet]
 public async Task<IActionResult> Profile()
 {
  var user=await users.GetUserAsync(User);
  if(user is null)return Challenge();
  return View(new ProfileViewModel{FirstName=user.FirstName,LastName=user.LastName,Email=user.Email??"",PhoneNumber=user.PhoneNumber,Gender=user.Gender,Address=user.Address});
 }
 [Authorize, HttpPost, ValidateAntiForgeryToken]
 public async Task<IActionResult> Profile(ProfileViewModel model)
 {
  if(!ModelState.IsValid)return View(model);
  var user=await users.GetUserAsync(User);
  if(user is null)return Challenge();
  user.FirstName=model.FirstName.Trim();
  user.LastName=model.LastName.Trim();
  user.Email=user.UserName=model.Email.Trim();
  user.PhoneNumber=string.IsNullOrWhiteSpace(model.PhoneNumber)?null:model.PhoneNumber.Trim();
  user.Gender=string.IsNullOrWhiteSpace(model.Gender)?null:model.Gender.Trim();
  user.Address=string.IsNullOrWhiteSpace(model.Address)?null:model.Address.Trim();
  var result=await users.UpdateAsync(user);
  if(!result.Succeeded)
  {
   foreach(var error in result.Errors)ModelState.AddModelError("",error.Description);
   return View(model);
  }
  await signIn.RefreshSignInAsync(user);
  TempData["ActivitySuccess"]="Profilio duomenys atnaujinti.";
  return RedirectToAction(nameof(Profile));
 }
 [Authorize, HttpGet]
 public IActionResult ChangePassword()=>View(new ChangePasswordViewModel());
 [Authorize, HttpPost, ValidateAntiForgeryToken]
 public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
 {
  if(!ModelState.IsValid)return View(model);
  var user=await users.GetUserAsync(User);
  if(user is null)return Challenge();
  var result=await users.ChangePasswordAsync(user,model.CurrentPassword,model.NewPassword);
  if(!result.Succeeded)
  {
   foreach(var error in result.Errors)ModelState.AddModelError("",error.Description);
   return View(model);
  }
  await signIn.RefreshSignInAsync(user);
  TempData["ActivitySuccess"]="Slaptažodis pakeistas.";
  return RedirectToAction(nameof(Profile));
 }
 [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Logout(){await signIn.SignOutAsync();return RedirectToAction("Login");} public IActionResult AccessDenied()=>View();
}
