using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SSKT_Events.Data;
using SSKT_Events.Models;

namespace SSKT_Events.Controllers;

[Authorize(Roles = "Organizer")]
public class OrganizerController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public OrganizerController(
        ApplicationDbContext context,
        UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // Organizer's profile
    private async Task<Organizer?> GetCurrentOrganizerAsync()
    {
        var userId = _userManager.GetUserId(User);

        if (userId == null)
            return null;

        return await _context.Organizers
            .FirstOrDefaultAsync(o => o.UserId == userId);
    }

    // Dashboard
    public async Task<IActionResult> Index()
    {
        var organizer = await GetCurrentOrganizerAsync();

        if (organizer == null)
            return NotFound();

        var partnerIds = await _context.OrganizerSuppliers
            .Where(p =>
                p.OrganizerId == organizer.Id &&
                p.Status == "Accepted")
            .Select(p => p.SupplierId)
            .ToListAsync();

        var packageIds = await _context.EventPackages
            .Where(p => p.OrganizerId == organizer.Id)
            .Select(p => p.Id)
            .ToListAsync();

        ViewBag.Organizer = organizer;

        // Statistics
        ViewBag.TotalPackages = packageIds.Count;
        ViewBag.TotalSuppliers = partnerIds.Count;

        ViewBag.TotalServices = await _context.SupplierServices
            .CountAsync(s =>
                s.IsActive &&
                partnerIds.Contains(s.SupplierId));

        ViewBag.TotalEvents = await _context.SupplierBookings
            .Where(b =>
                b.PackageId.HasValue &&
                packageIds.Contains(b.PackageId.Value) &&
                partnerIds.Contains(b.SupplierId))
            .Select(b => b.EventId)
            .Distinct()
            .CountAsync();

        // Partner suppliers
        ViewBag.Suppliers = await _context.Suppliers
            .Where(s => partnerIds.Contains(s.Id))
            .ToListAsync();

        // Available services
        ViewBag.Services = await _context.SupplierServices
            .Where(s =>
                s.IsActive &&
                partnerIds.Contains(s.SupplierId))
            .ToListAsync();

        return View();
    }

    // Suppliers view
    public async Task<IActionResult> Suppliers()
    {
        var organizer = await GetCurrentOrganizerAsync();

        if (organizer == null)
            return NotFound();

        var partnerships = await _context.OrganizerSuppliers
            .Where(p => p.OrganizerId == organizer.Id)
            .ToListAsync();

        ViewBag.Partnerships = partnerships;

        var suppliers = await _context.Suppliers
            .ToListAsync();

        return View(suppliers);
    }

    // Request partnership
    [HttpPost]
    public async Task<IActionResult> ConnectSupplier(int supplierId)
    {
        var organizer = await GetCurrentOrganizerAsync();

        if (organizer == null)
            return NotFound();

        var supplier = await _context.Suppliers
            .FirstOrDefaultAsync(s => s.Id == supplierId);

        if (supplier == null)
            return NotFound();

        var partnership = await _context.OrganizerSuppliers
            .FirstOrDefaultAsync(p =>
                p.OrganizerId == organizer.Id &&
                p.SupplierId == supplierId);

        // If pending, user can't send a request
        if (partnership != null &&
            (partnership.Status == "Pending" ||
            partnership.Status == "Accepted"))
        {
            return RedirectToAction(nameof(Suppliers));
        }

        // Request partnership
        if (partnership == null)
        {
            partnership = new OrganizerSupplier
            {
                OrganizerId = organizer.Id,
                SupplierId = supplierId,
                Status = "Pending"
            };

            _context.OrganizerSuppliers.Add(partnership);
        }
        else
        {
            // New request if previously rejected
            partnership.Status = "Pending";
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Suppliers));
    }

    // Packages
    public async Task<IActionResult> Packages()
    {
        var organizer = await GetCurrentOrganizerAsync();

        if (organizer == null)
            return NotFound();

        ViewBag.Organizer = organizer;

        var partnerIds = await _context.OrganizerSuppliers
    .Where(p =>
        p.OrganizerId == organizer.Id &&
        p.Status == "Accepted")
    .Select(p => p.SupplierId)
    .ToListAsync();

ViewBag.Services = await _context.SupplierServices
    .Where(s =>
        s.IsActive &&
        partnerIds.Contains(s.SupplierId))
    .ToListAsync();
        var myPackages = await _context.EventPackages
            .Include(p => p.PackageServices)
            .Where(p => p.OrganizerId == organizer.Id && !p.IsArchived)
            .ToListAsync();

        foreach (var package in myPackages)
        {
            package.ServiceIds = package.PackageServices
                .Select(ps => ps.ServiceId)
                .ToList();
        }

        return View(myPackages);
    }

    // Publish or unpublish package
    [HttpPost]
    public async Task<IActionResult> TogglePublish(int packageId)
    {
        var organizer = await GetCurrentOrganizerAsync();

        if (organizer == null)
            return NotFound();

        var package = await _context.EventPackages
            .FirstOrDefaultAsync(p => p.Id == packageId &&
                p.OrganizerId == organizer.Id &&
                !p.IsArchived);

        if (package == null)
            return NotFound();

        package.IsPublished = !package.IsPublished;

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Packages));
    }

    // Archive package (soft deletion lng since it's a bit complicated for us to delete data tied to many things)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePackage(int packageId)
    {
        var organizer = await GetCurrentOrganizerAsync();
        if (organizer == null) return NotFound();

        var package = await _context.EventPackages
            .FirstOrDefaultAsync(p => p.Id == packageId &&
                                    p.OrganizerId == organizer.Id &&
                                    !p.IsArchived);

        if (package == null) return NotFound();

        var hasActiveEvents = await _context.SupplierBookings
            .AnyAsync(b => b.PackageId == packageId &&
                        b.Event != null &&
                        b.Event.Status != EventStatus.Completed &&
                        b.Event.Status != EventStatus.Cancelled);

        if (hasActiveEvents)
        {
            TempData["Error"] = "This package cannot be deleted because it is still booked.";
            return RedirectToAction(nameof(Packages));
        }

        package.IsArchived = true;
        package.IsPublished = false;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Package deleted successfully.";

        return RedirectToAction(nameof(Packages));
    }

    // Create package
    [HttpGet]
    public async Task<IActionResult> CreatePackage()
    {
        var organizer = await GetCurrentOrganizerAsync();

        if (organizer == null)
            return NotFound();

        var partnerIds = await _context.OrganizerSuppliers
    .Where(p =>
        p.OrganizerId == organizer.Id &&
        p.Status == "Accepted")
    .Select(p => p.SupplierId)
    .ToListAsync();
    
        ViewBag.Organizer = organizer;

        ViewBag.Suppliers = await _context.Suppliers
            .Where(s => partnerIds.Contains(s.Id))
            .ToListAsync();

        ViewBag.Services = await _context.SupplierServices
            .Where(s => s.IsActive &&
                        partnerIds.Contains(s.SupplierId))
            .ToListAsync();

        return View();
    }

    // Create package
    [HttpPost]
    public async Task<IActionResult> CreatePackage(
        string name,
        string description,
        List<int>? serviceIds)
    {
        var organizer = await GetCurrentOrganizerAsync();

        if (organizer == null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Package name is required.";
            return RedirectToAction(nameof(CreatePackage));
        }

        var selectedIds = serviceIds?.Distinct().ToList()
            ?? new List<int>();

        if (selectedIds.Count == 0)
        {
            TempData["Error"] = "Pick at least one service for the package.";

            return RedirectToAction(nameof(CreatePackage));
        }

        // Accepted partner ID
        var partnerIds = await _context.OrganizerSuppliers
            .Where(p =>
                p.OrganizerId == organizer.Id &&
                p.Status == "Accepted")
            .Select(p => p.SupplierId)
            .ToListAsync();

        // Active services from partnered suppliers are allowed
        var selectedServices = await _context.SupplierServices
            .Where(s =>
                selectedIds.Contains(s.Id) &&
                s.IsActive &&
                partnerIds.Contains(s.SupplierId))
            .ToListAsync();

        if (selectedServices.Count != selectedIds.Count)
        {
            TempData["Error"] = "One or more selected services are invalid or unavailable.";

            return RedirectToAction(nameof(CreatePackage));
        }

        var total = selectedServices.Sum(s => s.Price);
        var package = new EventPackage
        {
            OrganizerId = organizer.Id,
            Name = name.Trim(),
            Description = description ?? "",
            Price = total,
            IsPublished = false,
            PackageServices = selectedServices
                .Select(s => new PackageService
                {
                    ServiceId = s.Id
                })
                .ToList()
        };

        _context.EventPackages.Add(package);

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Packages));
    }
}
