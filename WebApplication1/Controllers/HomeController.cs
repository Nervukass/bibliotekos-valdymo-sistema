using Microsoft.AspNetCore.Mvc;
namespace WebApplication1.Controllers;
public class HomeController : Controller { public IActionResult Index()=>User.Identity?.IsAuthenticated==true?RedirectToAction("Catalog","Library"):RedirectToAction("Login","Account"); public IActionResult Privacy()=>View(); [Microsoft.AspNetCore.Authorization.Authorize] public IActionResult Logout()=>View(); }
