using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdminAuthAsp.Controllers;

[Authorize]
public class DashboardController : Controller
{
    [HttpGet("admin/dashboard")]
    public IActionResult Index()
    {
        ViewData["UserName"] = User.Identity?.Name ?? "Admin";
        return View();
    }
}
