using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SSKT_Events.Models;

namespace SSKT_Events.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (!User.Identity!.IsAuthenticated)
        {
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        if (User.IsInRole("Client"))
            return RedirectToAction("Index", "CustomerDashboard");

        if (User.IsInRole("Organizer"))
            return RedirectToAction("Index", "Organizer");

        if (User.IsInRole("Supplier"))
            return RedirectToAction("Index", "Supplier");

        return Forbid();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }
}