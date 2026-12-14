using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Unimart.Models.Enums;
using Unimart.Services.SystemAdmin;

namespace Unimart.Controllers;

[Authorize(Roles = "SystemAdmin")]
public class AdminController : Controller
{
    private readonly ISystemAdminService _adminService;

    public AdminController(ISystemAdminService adminService)
    {
        _adminService = adminService;
    }

    private int CurrentAdminId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(
        string tab = "overview",
        string? userSearch = null,
        UserRole? roleFilter = null,
        string? reportStatus = null,
        string reportDataset = "audit",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null)
    {
        var model = await _adminService.GetDashboardAsync(
            tab,
            userSearch,
            roleFilter,
            reportStatus,
            reportDataset,
            reportDepartment,
            reportStartDate,
            reportEndDate);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateUserRole(int targetUserId, UserRole newRole)
    {
        var result = await _adminService.UpdateUserRoleAsync(CurrentAdminId, targetUserId, newRole);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "users" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserStatus(int targetUserId)
    {
        var result = await _adminService.ToggleUserStatusAsync(CurrentAdminId, targetUserId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "users" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleEmailVerification(int targetUserId)
    {
        var result = await _adminService.ToggleEmailVerificationAsync(CurrentAdminId, targetUserId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "users" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModerateReport(int reportId, string resolution, bool hideOrRemoveItem = false, string? adminNotes = null)
    {
        var result = await _adminService.ModerateReportAsync(CurrentAdminId, reportId, resolution, hideOrRemoveItem, adminNotes);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "moderation" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleListingAvailability(int itemId)
    {
        var result = await _adminService.ToggleListingAvailabilityAsync(CurrentAdminId, itemId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "moderation" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteListing(int itemId)
    {
        var result = await _adminService.DeleteListingAsync(CurrentAdminId, itemId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "moderation" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCategory(string department, string subjectCode, string subjectTitle)
    {
        var result = await _adminService.AddCategoryAsync(CurrentAdminId, department, subjectCode, subjectTitle);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "categories" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(int categoryId, string department, string subjectCode, string subjectTitle)
    {
        var result = await _adminService.UpdateCategoryAsync(CurrentAdminId, categoryId, department, subjectCode, subjectTitle);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "categories" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCategoryStatus(int categoryId)
    {
        var result = await _adminService.ToggleCategoryStatusAsync(CurrentAdminId, categoryId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Index), new { tab = "categories" });
    }

    [HttpGet]
    public async Task<IActionResult> ExportReport(
        string reportDataset = "audit",
        string format = "csv",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null)
    {
        var (fileName, contentType, content) = await _adminService.ExportFilteredReportAsync(
            CurrentAdminId,
            reportDataset,
            format,
            reportDepartment,
            reportStartDate,
            reportEndDate);

        return File(content, contentType, fileName);
    }
}