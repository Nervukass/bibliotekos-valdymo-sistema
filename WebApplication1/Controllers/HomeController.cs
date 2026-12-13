using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

public class HomeController : Controller
{
    private const string RoleSessionKey = "LibraryRole";
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger)
    {
        _logger = logger;
    }

    public IActionResult Index()
    {
        ViewBag.Message = TempData["RoleMessage"];
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SelectRole(string role, int clientId = 1)
    {
        if (!LibraryRoles.All.Contains(role))
        {
            TempData["RoleMessage"] = "Pasirinkite vieną iš pateiktų rolių.";
            return RedirectToAction(nameof(Index));
        }

        if (role == LibraryRoles.Client && !LibraryActivityStore.Clients.Any(client => client.Id == clientId))
        {
            TempData["RoleMessage"] = "Pasirinkite demonstracinę kliento paskyrą.";
            return RedirectToAction(nameof(Index));
        }

        HttpContext.Session.Remove("LibraryClientId");
        HttpContext.Response.Cookies.Delete("LibraryClientId");
        var roleCookie = new CookieOptions { HttpOnly = true, IsEssential = true, SameSite = SameSiteMode.Lax };
        HttpContext.Response.Cookies.Append("LibraryRole", role, roleCookie);
        if (role == LibraryRoles.Client)
        {
            HttpContext.Session.SetInt32("LibraryClientId", clientId);
            HttpContext.Response.Cookies.Append("LibraryClientId", clientId.ToString(), roleCookie);
        }
        HttpContext.Session.SetString(RoleSessionKey, role);
        return role switch
        {
            LibraryRoles.Librarian => RedirectToAction("Dashboard", "Library"),
            LibraryRoles.Administrator => RedirectToAction("Page", "Library", new { id = "admin-dashboard" }),
            _ => RedirectToAction("Page", "Library", new { id = "profile" })
        };
    }

    [HttpGet]
    public IActionResult Logout()
    {
        var role = HttpContext.Session.GetString(RoleSessionKey) ?? HttpContext.Request.Cookies["LibraryRole"];
        return role is null
            ? RedirectToAction(nameof(Index))
            : View();
    }

    [HttpPost]
    [ActionName(nameof(Logout))]
    [ValidateAntiForgeryToken]
    public IActionResult ConfirmLogout()
    {
        HttpContext.Session.Remove(RoleSessionKey);
        HttpContext.Session.Remove("LibraryClientId");
        HttpContext.Response.Cookies.Delete("LibraryRole");
        HttpContext.Response.Cookies.Delete("LibraryClientId");
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
