using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    [Authorize(Roles = LibraryRoles.Client), HttpGet]
    public async Task<IActionResult> Recommendations(
        [FromServices] BookRecommendationService recommendationService)
    {
        var recommendations = await recommendationService.GetRecommendationsAsync(UserId);
        return View(recommendations);
    }
}
