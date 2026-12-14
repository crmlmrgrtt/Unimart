using Unimart.Models.Enums;
using Unimart.Models.Student;

namespace Unimart.Services;

public interface IReservationService
{
    Task<MyReservationsViewModel> GetMyReservationsAsync(
        int studentId,
        string activeTab,
        string reportDataset = "outgoing",
        TransactionType? reportTransactionType = null,
        ReservationStatus? reportStatus = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null);

    Task<ReservationDetailsViewModel?> GetReservationDetailsAsync(int studentId, int reservationId);
    Task<(bool Success, string Message, int? ReservationId)> CreateReservationAsync(int studentId, int itemId, int quantity, string? initialMessage);
    Task<(bool Success, string Message)> ConfirmReservationAsync(int sellerId, int reservationId);
    Task<(bool Success, string Message)> DeclineReservationAsync(int sellerId, int reservationId);
    Task<(bool Success, string Message)> CompleteReservationAsync(int sellerId, int reservationId);
    Task<(bool Success, string Message)> CancelReservationAsync(int buyerId, int reservationId);
    Task<(bool Success, string Message)> SendMessageAsync(int senderId, int reservationId, string content);

    Task<(string FileName, string ContentType, byte[] Content)> ExportStudentReportAsync(
        int studentId,
        string reportDataset,
        string format,
        TransactionType? transactionType,
        ReservationStatus? status,
        DateTime? startDate,
        DateTime? endDate);
}