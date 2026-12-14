using Unimart.Models.BookstoreAdmin;
using Unimart.Models.Enums;

namespace Unimart.Services.BookstoreAdmin;

public interface IBookstoreInventoryService
{
    Task<BookstoreInventoryViewModel> GetDashboardAsync(
        string activeTab,
        string? searchTerm,
        string? stockFilter,
        string? stubSearch,
        ReservationStatus? statusFilter,
        string reportType = "sales",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null,
        string? reportStockStatus = null);

    Task<(bool Success, string Message)> AddStoreItemAsync(int bookstoreAdminId, StoreItemFormViewModel model);
    Task<(bool Success, string Message)> UpdateStoreItemAsync(int bookstoreAdminId, StoreItemFormViewModel model);
    Task<(bool Success, string Message)> AdjustStockAsync(int bookstoreAdminId, int itemId, int delta);
    Task<(bool Success, string Message)> ToggleItemAvailabilityAsync(int bookstoreAdminId, int itemId);
    Task<(bool Success, string Message)> FulfillReservationAsync(int bookstoreAdminId, int reservationId);
    Task<(bool Success, string Message)> DeclineReservationAsync(int bookstoreAdminId, int reservationId);
    Task<(bool Success, string Message)> CancelReservationAsync(int bookstoreAdminId, int reservationId);

    Task<(string FileName, string ContentType, byte[] Content)> ExportFilteredReportAsync(
        string reportType,
        string format,
        string? department,
        DateTime? startDate,
        DateTime? endDate,
        string? stockStatus);
}