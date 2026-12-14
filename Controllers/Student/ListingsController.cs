using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Unimart.Models.Enums;
using Unimart.Models.Student;
using Unimart.Services;

namespace Unimart.Controllers.Student;

[Authorize(Roles = "Student")]
public class ListingsController : Controller
{
    private readonly IListingService _listingService;

    public ListingsController(IListingService listingService)
    {
        _listingService = listingService;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm = null,
        string? department = null,
        string? subjectCode = null,
        TransactionType? transactionType = null,
        ItemCondition? condition = null,
        string sourceFilter = "all")
    {
        var model = await _listingService.GetMarketplaceFeedAsync(
            searchTerm, department, subjectCode, transactionType, condition, sourceFilter);

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await _listingService.GetListingDetailsAsync(CurrentUserId, id);
        if (model == null)
            return NotFound();

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = await _listingService.GetCreateFormAsync();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateListingViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var refreshed = await _listingService.GetCreateFormAsync();
            model.ActiveCategories = refreshed.ActiveCategories;
            return View(model);
        }

        var result = await _listingService.CreateListingAsync(CurrentUserId, model);
        if (!result.Success)
        {
            TempData["ListingError"] = result.Message;
            var refreshed = await _listingService.GetCreateFormAsync();
            model.ActiveCategories = refreshed.ActiveCategories;
            return View(model);
        }

        TempData["ListingSuccess"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.ItemId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _listingService.GetEditFormAsync(CurrentUserId, id);
        if (model == null)
            return NotFound();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CreateListingViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var refreshed = await _listingService.GetCreateFormAsync();
            model.ActiveCategories = refreshed.ActiveCategories;
            return View(model);
        }

        var result = await _listingService.UpdateListingAsync(CurrentUserId, model);
        if (!result.Success)
        {
            TempData["ListingError"] = result.Message;
            var refreshed = await _listingService.GetCreateFormAsync();
            model.ActiveCategories = refreshed.ActiveCategories;
            return View(model);
        }

        TempData["ListingSuccess"] = result.Message;
        return RedirectToAction(nameof(MyListings));
    }

    [HttpGet]
    public async Task<IActionResult> MyListings()
    {
        var model = await _listingService.GetMyListingsAsync(CurrentUserId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability(int itemId)
    {
        var result = await _listingService.ToggleAvailabilityAsync(CurrentUserId, itemId);
        TempData[result.Success ? "ListingSuccess" : "ListingError"] = result.Message;
        return RedirectToAction(nameof(MyListings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Report(int itemId, string reason, string? details = null)
    {
        var result = await _listingService.ReportListingAsync(CurrentUserId, itemId, reason, details);
        TempData[result.Success ? "ListingSuccess" : "ListingError"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = itemId });
    }
}