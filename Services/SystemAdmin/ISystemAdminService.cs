using Unimart.Models.Enums;
using Unimart.Models.SystemAdmin;

namespace Unimart.Services.SystemAdmin;

public interface ISystemAdminService
{
    Task<SystemAdminDashboardViewModel> GetDashboardAsync(
        string activeTab,
        string? userSearch,
        UserRole? roleFilter,
        string? reportStatus,
        string reportDataset = "audit",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null);

    Task<(bool Success, string Message)> UpdateUserRoleAsync(int adminId, int targetUserId, UserRole newRole);
    Task<(bool Success, string Message)> ToggleUserStatusAsync(int adminId, int targetUserId);
    Task<(bool Success, string Message)> ToggleEmailVerificationAsync(int adminId, int targetUserId);
    Task<(bool Success, string Message)> ModerateReportAsync(int adminId, int reportId, string resolution, bool hideOrRemoveItem, string? adminNotes);
    Task<(bool Success, string Message)> ToggleListingAvailabilityAsync(int adminId, int itemId);
    Task<(bool Success, string Message)> DeleteListingAsync(int adminId, int itemId);
    Task<(bool Success, string Message)> AddCategoryAsync(int adminId, string department, string subjectCode, string subjectTitle);
    Task<(bool Success, string Message)> UpdateCategoryAsync(int adminId, int categoryId, string department, string subjectCode, string subjectTitle);
    Task<(bool Success, string Message)> ToggleCategoryStatusAsync(int adminId, int categoryId);

    Task<(string FileName, string ContentType, byte[] Content)> ExportFilteredReportAsync(
        int adminId,
        string reportDataset,
        string format,
        string? department,
        DateTime? startDate,
        DateTime? endDate);
}