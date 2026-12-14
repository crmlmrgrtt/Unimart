using System.ComponentModel.DataAnnotations;
using Unimart.Models;
using Unimart.Models.Enums;

namespace Unimart.Models.BookstoreAdmin;

public class BookstoreInventoryViewModel
{
    // Active tab: "inventory", "pickups", or "reports"
    public string ActiveTab { get; set; } = "inventory";

    // Inventory & Pickup Filter inputs
    public string? SearchTerm { get; set; }
    public string? StockFilter { get; set; } // "all", "low", "out"
    public string? StubSearch { get; set; }
    public ReservationStatus? StatusFilter { get; set; }

    // Reports Tab Filter inputs
    public string ReportType { get; set; } = "sales"; // "sales" or "inventory"
    public string? ReportDepartment { get; set; }
    public DateTime? ReportStartDate { get; set; }
    public DateTime? ReportEndDate { get; set; }
    public string? ReportStockStatus { get; set; } // "all", "low", "out", "instock"

    // KPI Metrics
    public int TotalProducts { get; set; }
    public int TotalUnitsInStock { get; set; }
    public int LowStockCount { get; set; }
    public int PendingPickupsCount { get; set; }
    public int FulfilledPickupsCount { get; set; }

    // Report Summary Metrics
    public int ReportRowCount { get; set; }
    public int ReportTotalUnits { get; set; }
    public decimal ReportTotalAmount { get; set; }

    // Collections
    public List<AcademicItem> StoreItems { get; set; } = new();
    public List<Reservation> StoreReservations { get; set; } = new();
    public List<AcademicCategory> ActiveCategories { get; set; } = new();
    public List<string> AvailableDepartments { get; set; } = new();

    // Filtered Report Preview Lists
    public List<Reservation> FilteredSalesReport { get; set; } = new();
    public List<AcademicItem> FilteredInventoryReport { get; set; } = new();
}

public class StoreItemFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    public string Description { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string SubjectCode { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Department { get; set; } = string.Empty;

    [Range(0, 999999)]
    public decimal Price { get; set; }

    [Range(0, 10000)]
    public int Quantity { get; set; } = 1;

    public bool IsAvailable { get; set; } = true;
}