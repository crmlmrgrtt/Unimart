using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Unimart.Models.Enums;
using Unimart.Services;

namespace Unimart.Controllers.Student;

[Authorize(Roles = "Student")]
public class ReservationsController : Controller
{
    private readonly IReservationService _reservationService;

    public ReservationsController(IReservationService reservationService)
    {
        _reservationService = reservationService;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(
        string tab = "outgoing",
        string reportDataset = "outgoing",
        TransactionType? reportTransactionType = null,
        ReservationStatus? reportStatus = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null)
    {
        var model = await _reservationService.GetMyReservationsAsync(
            CurrentUserId,
            tab,
            reportDataset,
            reportTransactionType,
            reportStatus,
            reportStartDate,
            reportEndDate);

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ExportReport(
        string reportDataset = "outgoing",
        string format = "csv",
        TransactionType? reportTransactionType = null,
        ReservationStatus? reportStatus = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null)
    {
        var (fileName, contentType, content) = await _reservationService.ExportStudentReportAsync(
            CurrentUserId,
            reportDataset,
            format,
            reportTransactionType,
            reportStatus,
            reportStartDate,
            reportEndDate);

        return File(content, contentType, fileName);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await _reservationService.GetReservationDetailsAsync(CurrentUserId, id);
        if (model == null)
            return NotFound();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int itemId, int quantity = 1, string? initialMessage = null)
    {
        var result = await _reservationService.CreateReservationAsync(CurrentUserId, itemId, quantity, initialMessage);
        if (!result.Success)
        {
            TempData["ListingError"] = result.Message;
            return RedirectToAction("Details", "Listings", new { id = itemId });
        }

        TempData["ReservationSuccess"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.ReservationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int reservationId)
    {
        var result = await _reservationService.ConfirmReservationAsync(CurrentUserId, reservationId);
        TempData[result.Success ? "ReservationSuccess" : "ReservationError"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = reservationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(int reservationId)
    {
        var result = await _reservationService.DeclineReservationAsync(CurrentUserId, reservationId);
        TempData[result.Success ? "ReservationSuccess" : "ReservationError"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = reservationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int reservationId)
    {
        var result = await _reservationService.CompleteReservationAsync(CurrentUserId, reservationId);
        TempData[result.Success ? "ReservationSuccess" : "ReservationError"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = reservationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int reservationId)
    {
        var result = await _reservationService.CancelReservationAsync(CurrentUserId, reservationId);
        TempData[result.Success ? "ReservationSuccess" : "ReservationError"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = reservationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendMessage(int reservationId, string content)
    {
        var result = await _reservationService.SendMessageAsync(CurrentUserId, reservationId, content);
        if (!result.Success)
        {
            TempData["ReservationError"] = result.Message;
        }
        return RedirectToAction(nameof(Details), new { id = reservationId });
    }
}