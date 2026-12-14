using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Unimart.Models.BookstoreAdmin;
using Unimart.Models.Enums;
using Unimart.Services.BookstoreAdmin;

namespace Unimart.Controllers.BookstoreAdmin;

[Authorize(Roles = "BookstoreAdmin")]
public class BookstoreInventoryController : Controller
{
    private readonly IBookstoreInventoryService _bookstoreService;

    public BookstoreInventoryController(IBookstoreInventoryService bookstoreService)
    {
        _bookstoreService = bookstoreService;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(
        string tab = "inventory",
        string? searchTerm = null,
        string? stockFilter = null,
        string? stubSearch = null,
        ReservationStatus? statusFilter = null,
        string reportType = "sales",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null,
        string? reportStockStatus = null)
    {
        var model = await _bookstoreService.GetDashboardAsync(
            tab,
            searchTerm,
            stockFilter,
            stubSearch,
            statusFilter,
            reportType,
            reportDepartment,
            reportStartDate,
            reportEndDate,
            reportStockStatus);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddItem(StoreItemFormViewModel model)
    {
        var result = await _bookstoreService.AddStoreItemAsync(CurrentUserId, model);
        TempData[result.Success ? "StoreSuccess" : "StoreError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "inventory" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditItem(StoreItemFormViewModel model)
    {
        var result = await _bookstoreService.UpdateStoreItemAsync(CurrentUserId, model);
        TempData[result.Success ? "StoreSuccess" : "StoreError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "inventory" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdjustStock(int itemId, int delta)
    {
        var result = await _bookstoreService.AdjustStockAsync(CurrentUserId, itemId, delta);
        TempData[result.Success ? "StoreSuccess" : "StoreError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "inventory" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability(int itemId)
    {
        var result = await _bookstoreService.ToggleItemAvailabilityAsync(CurrentUserId, itemId);
        TempData[result.Success ? "StoreSuccess" : "StoreError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "inventory" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FulfillReservation(int reservationId)
    {
        var result = await _bookstoreService.FulfillReservationAsync(CurrentUserId, reservationId);
        TempData[result.Success ? "StoreSuccess" : "StoreError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "pickups" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclineReservation(int reservationId)
    {
        var result = await _bookstoreService.DeclineReservationAsync(CurrentUserId, reservationId);
        TempData[result.Success ? "StoreSuccess" : "StoreError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "pickups" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelReservation(int reservationId)
    {
        var result = await _bookstoreService.CancelReservationAsync(CurrentUserId, reservationId);
        TempData[result.Success ? "StoreSuccess" : "StoreError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "pickups" });
    }

    [HttpGet]
    public async Task<IActionResult> ExportReport(
        string reportType = "sales",
        string format = "csv",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null,
        string? reportStockStatus = null)
    {
        var (fileName, contentType, content) = await _bookstoreService.ExportFilteredReportAsync(
            reportType,
            format,
            reportDepartment,
            reportStartDate,
            reportEndDate,
            reportStockStatus);

        return File(content, contentType, fileName);
    }
}