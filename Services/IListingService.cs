using Unimart.Models.Enums;
using Unimart.Models.Student;

namespace Unimart.Services;

public interface IListingService
{
    Task<MarketplaceFeedViewModel> GetMarketplaceFeedAsync(
        string? searchTerm,
        string? department,
        string? subjectCode,
        TransactionType? transactionType,
        ItemCondition? condition,
        string sourceFilter);

    Task<CreateListingViewModel> GetCreateFormAsync();
    Task<CreateListingViewModel?> GetEditFormAsync(int studentId, int itemId);
    Task<(bool Success, string Message, int? ItemId)> CreateListingAsync(int studentId, CreateListingViewModel model);
    Task<(bool Success, string Message)> UpdateListingAsync(int studentId, CreateListingViewModel model);
    Task<(bool Success, string Message)> ToggleAvailabilityAsync(int studentId, int itemId);
    Task<ListingDetailsViewModel?> GetListingDetailsAsync(int currentUserId, int itemId);
    Task<MyListingsViewModel> GetMyListingsAsync(int studentId);
    Task<(bool Success, string Message)> ReportListingAsync(int reporterId, int itemId, string reason, string? details = null);
}