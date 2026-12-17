using Microsoft.AspNetCore.Mvc;

namespace AdminAuthAsp.Controllers;

public class AuthController : Controller
{
    // GET: /admin/login
    [HttpGet("admin/login")]
    public IActionResult Login()
    {
        return View();
    }
}
