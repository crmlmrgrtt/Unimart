using Microsoft.EntityFrameworkCore;
using Unimart.Data;
using Unimart.Models;
using Unimart.Models.Enums;
using Unimart.Models.Student;

namespace Unimart.Services;

public class ListingService : IListingService
{
    private readonly UnimartDbContext _context;

    public ListingService(UnimartDbContext context)
    {
        _context = context;
    }

    public async Task<MarketplaceFeedViewModel> GetMarketplaceFeedAsync(
        string? searchTerm,
        string? department,
        string? subjectCode,
        TransactionType? transactionType,
        ItemCondition? condition,
        string sourceFilter)
    {
        var query = _context.AcademicItems
            .Include(i => i.Owner)
            .Where(i => i.IsAvailable && i.Quantity > 0);

        if (sourceFilter == "peer")
        {
            query = query.Where(i => !i.IsInstitutionalStoreItem);
        }
        else if (sourceFilter == "bookstore")
        {
            query = query.Where(i => i.IsInstitutionalStoreItem);
        }

        if (!string.IsNullOrWhiteSpace(department))
        {
            var dept = department.Trim();
            query = query.Where(i => i.Department == dept);
        }

        if (!string.IsNullOrWhiteSpace(subjectCode))
        {
            var code = subjectCode.Trim().ToUpperInvariant();
            query = query.Where(i => i.SubjectCode == code);
        }

        if (transactionType.HasValue)
        {
            query = query.Where(i => i.TransactionType == transactionType.Value);
        }

        if (condition.HasValue)
        {
            query = query.Where(i => i.Condition == condition.Value);
        }

        var items = await query
            .OrderByDescending(i => i.IsInstitutionalStoreItem)
            .ThenByDescending(i => i.CreatedAt)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            items = items.Where(i =>
                i.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                i.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                i.SubjectCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                i.Department.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var activeCategories = await _context.AcademicCategories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Department)
            .ThenBy(c => c.SubjectCode)
            .ToListAsync();

        var departments = activeCategories
            .Select(c => c.Department)
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        return new MarketplaceFeedViewModel
        {
            SearchTerm = searchTerm,
            Department = department,
            SubjectCode = subjectCode,
            TransactionType = transactionType,
            Condition = condition,
            SourceFilter = string.IsNullOrWhiteSpace(sourceFilter) ? "all" : sourceFilter,
            Items = items,
            ActiveCategories = activeCategories,
            Departments = departments
        };
    }

    public async Task<CreateListingViewModel> GetCreateFormAsync()
    {
        var activeCategories = await _context.AcademicCategories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Department)
            .ThenBy(c => c.SubjectCode)
            .ToListAsync();

        return new CreateListingViewModel
        {
            ActiveCategories = activeCategories
        };
    }

    public async Task<CreateListingViewModel?> GetEditFormAsync(int studentId, int itemId)
    {
        var item = await _context.AcademicItems
            .FirstOrDefaultAsync(i => i.Id == itemId && i.OwnerId == studentId && !i.IsInstitutionalStoreItem);

        if (item == null)
            return null;

        var activeCategories = await _context.AcademicCategories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Department)
            .ThenBy(c => c.SubjectCode)
            .ToListAsync();

        return new CreateListingViewModel
        {
            Id = item.Id,
            Title = item.Title,
            Description = item.Description,
            SubjectCode = item.SubjectCode,
            Department = item.Department,
            TransactionType = item.TransactionType,
            Condition = item.Condition,
            Price = item.Price,
            Quantity = item.Quantity,
            ActiveCategories = activeCategories
        };
    }

    public async Task<(bool Success, string Message, int? ItemId)> CreateListingAsync(int studentId, CreateListingViewModel model)
    {
        decimal normalizedPrice = model.TransactionType == TransactionType.Donation ? 0m : model.Price;

        if (model.TransactionType != TransactionType.Donation && normalizedPrice <= 0)
            return (false, "Please set a valid price greater than ₱0.00 for Sale or Rent listings.", null);

        var item = new AcademicItem
        {
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            SubjectCode = model.SubjectCode.Trim().ToUpperInvariant(),
            Department = model.Department.Trim(),
            TransactionType = model.TransactionType,
            Condition = model.Condition,
            Price = normalizedPrice,
            Quantity = model.Quantity,
            IsInstitutionalStoreItem = false,
            IsAvailable = true,
            OwnerId = studentId,
            CreatedAt = DateTime.UtcNow
        };

        _context.AcademicItems.Add(item);
        await _context.SaveChangesAsync();

        return (true, $"Published '{item.Title}' to the DWCC Campus Marketplace!", item.Id);
    }

    public async Task<(bool Success, string Message)> UpdateListingAsync(int studentId, CreateListingViewModel model)
    {
        var item = await _context.AcademicItems
            .FirstOrDefaultAsync(i => i.Id == model.Id && i.OwnerId == studentId && !i.IsInstitutionalStoreItem);

        if (item == null)
            return (false, "Listing not found or you do not have permission to edit it.");

        decimal normalizedPrice = model.TransactionType == TransactionType.Donation ? 0m : model.Price;

        if (model.TransactionType != TransactionType.Donation && normalizedPrice <= 0)
            return (false, "Please set a valid price greater than ₱0.00 for Sale or Rent listings.");

        item.Title = model.Title.Trim();
        item.Description = model.Description.Trim();
        item.SubjectCode = model.SubjectCode.Trim().ToUpperInvariant();
        item.Department = model.Department.Trim();
        item.TransactionType = model.TransactionType;
        item.Condition = model.Condition;
        item.Price = normalizedPrice;
        item.Quantity = model.Quantity;
        item.IsAvailable = model.Quantity > 0;

        await _context.SaveChangesAsync();
        return (true, $"Updated listing '{item.Title}'.");
    }

    public async Task<(bool Success, string Message)> ToggleAvailabilityAsync(int studentId, int itemId)
    {
        var item = await _context.AcademicItems
            .FirstOrDefaultAsync(i => i.Id == itemId && i.OwnerId == studentId && !i.IsInstitutionalStoreItem);

        if (item == null)
            return (false, "Listing not found.");

        if (!item.IsAvailable && item.Quantity <= 0)
            return (false, "Cannot republish an item with 0 quantity. Edit the listing to restock first.");

        item.IsAvailable = !item.IsAvailable;
        await _context.SaveChangesAsync();

        return (true, item.IsAvailable ? $"Republished '{item.Title}'." : $"Marked '{item.Title}' as unlisted.");
    }

    public async Task<ListingDetailsViewModel?> GetListingDetailsAsync(int currentUserId, int itemId)
    {
        var item = await _context.AcademicItems
            .Include(i => i.Owner)
            .FirstOrDefaultAsync(i => i.Id == itemId);

        if (item == null)
            return null;

        var activeReservation = await _context.Reservations
            .FirstOrDefaultAsync(r =>
                r.ItemId == itemId &&
                r.RequesterId == currentUserId &&
                (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed));

        var relatedItems = await _context.AcademicItems
            .Include(i => i.Owner)
            .Where(i => i.Id != itemId && i.IsAvailable && i.Quantity > 0 &&
                        (i.SubjectCode == item.SubjectCode || i.Department == item.Department))
            .OrderByDescending(i => i.CreatedAt)
            .Take(3)
            .ToListAsync();

        return new ListingDetailsViewModel
        {
            Item = item,
            IsOwner = item.OwnerId == currentUserId,
            HasActiveReservation = activeReservation != null,
            ActiveReservationId = activeReservation?.Id,
            RelatedItems = relatedItems
        };
    }

    public async Task<MyListingsViewModel> GetMyListingsAsync(int studentId)
    {
        var listings = await _context.AcademicItems
            .Where(i => i.OwnerId == studentId && !i.IsInstitutionalStoreItem)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();

        return new MyListingsViewModel
        {
            Listings = listings,
            ActiveCount = listings.Count(i => i.IsAvailable && i.Quantity > 0),
            UnlistedCount = listings.Count(i => !i.IsAvailable || i.Quantity == 0)
        };
    }

public async Task<(bool Success, string Message)> ReportListingAsync(int reporterId, int itemId, string reason, string? details = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return (false, "Please select a reason for reporting this listing.");

        var item = await _context.AcademicItems.FirstOrDefaultAsync(i => i.Id == itemId);
        if (item == null)
            return (false, "Listing not found.");

        if (item.OwnerId == reporterId)
            return (false, "You cannot report your own listing.");

        bool alreadyReported = await _context.ListingReports
            .AnyAsync(r => r.ItemId == itemId && r.ReporterId == reporterId && r.Status == "Pending");

        if (alreadyReported)
            return (false, "You have already submitted an open report for this listing.");

        var cleanReason = reason.Trim();
        if (cleanReason.Length > 100)
            cleanReason = cleanReason[..100];

        var cleanDetails = (details ?? string.Empty).Trim();
        if (cleanDetails.Length > 500)
            cleanDetails = cleanDetails[..500];

        _context.ListingReports.Add(new ListingReport
        {
            ItemId = itemId,
            ReporterId = reporterId,
            Reason = cleanReason,
            Details = cleanDetails,
            Status = "Pending",
            ReportedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        return (true, "Thank you. Your report has been forwarded to DWCC System Administrators for review.");
    }
}