using System.ComponentModel.DataAnnotations;
using Unimart.Models;
using Unimart.Models.Enums;

namespace Unimart.Models.Student;

public class MarketplaceFeedViewModel
{
    public string? SearchTerm { get; set; }
    public string? Department { get; set; }
    public string? SubjectCode { get; set; }
    public TransactionType? TransactionType { get; set; }
    public ItemCondition? Condition { get; set; }
    public string SourceFilter { get; set; } = "all"; // all | peer | bookstore

    public List<AcademicItem> Items { get; set; } = new();
    public List<AcademicCategory> ActiveCategories { get; set; } = new();
    public List<string> Departments { get; set; } = new();
}

public class CreateListingViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Item title is required.")]
    [StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please provide a clear item description.")]
    [StringLength(1000)]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Subject code or tag is required.")]
    [StringLength(30)]
    public string SubjectCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Department is required.")]
    [StringLength(100)]
    public string Department { get; set; } = string.Empty;

    [Required]
    public TransactionType TransactionType { get; set; } = TransactionType.Sale;

    [Required]
    public ItemCondition Condition { get; set; } = ItemCondition.BrandNew;

    [Range(0, 100000, ErrorMessage = "Price must be between 0 and 100,000.")]
    public decimal Price { get; set; }

    [Range(1, 500, ErrorMessage = "Quantity must be at least 1.")]
    public int Quantity { get; set; } = 1;

    public List<AcademicCategory> ActiveCategories { get; set; } = new();
}

public class ListingDetailsViewModel
{
    public AcademicItem Item { get; set; } = null!;
    public bool IsOwner { get; set; }
    public bool HasActiveReservation { get; set; }
    public int? ActiveReservationId { get; set; }
    public List<AcademicItem> RelatedItems { get; set; } = new();
}

public class MyListingsViewModel
{
    public List<AcademicItem> Listings { get; set; } = new();
    public int ActiveCount { get; set; }
    public int UnlistedCount { get; set; }
}