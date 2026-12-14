using Unimart.Models;
using Unimart.Models.Enums;

namespace Unimart.Models.SystemAdmin;

public class SystemAdminDashboardViewModel
{
    // Active tab ("overview", "users", "moderation", "categories", "audit")
    public string ActiveTab { get; set; } = "overview";

    // Filter inputs
    public string? UserSearch { get; set; }
    public UserRole? RoleFilter { get; set; }
    public string? ReportStatusFilter { get; set; }

    // KPI Metrics (Module 7)
    public int TotalUsers { get; set; }
    public int VerifiedUsers { get; set; }
    public int ActiveUsers { get; set; }
    public int StudentCount { get; set; }
    public int BookstoreAdminCount { get; set; }
    public int SystemAdminCount { get; set; }

    public int TotalListings { get; set; }
    public int AvailableListings { get; set; }
    public int SaleListingsCount { get; set; }
    public int RentListingsCount { get; set; }
    public int DonationListingsCount { get; set; }
    public int StoreListingsCount { get; set; }

    public int TotalReservations { get; set; }
    public int PendingReportsCount { get; set; }

    // Top Demanded Subject Codes
    public List<SubjectDemandSummary> TopSubjects { get; set; } = new();

    // Collections
    public List<User> Users { get; set; } = new();
    public List<ListingReport> Reports { get; set; } = new();
    public List<AcademicItem> Listings { get; set; } = new();
    public List<AcademicCategory> Categories { get; set; } = new();
    public List<SystemAuditLog> AuditLogs { get; set; } = new();

    // Reports Tab Filter inputs
    public string ReportDataset { get; set; } = "audit"; // "audit", "users", or "listings"
    public string? ReportDepartment { get; set; }
    public DateTime? ReportStartDate { get; set; }
    public DateTime? ReportEndDate { get; set; }

    // Report Summary Metrics
    public int ReportRowCount { get; set; }
    public List<string> AvailableDepartments { get; set; } = new();

    // Filtered Report Preview Collections
    public List<SystemAuditLog> FilteredAuditReport { get; set; } = new();
    public List<User> FilteredUsersReport { get; set; } = new();
    public List<AcademicItem> FilteredListingsReport { get; set; } = new();
}

public class SubjectDemandSummary
{
    public string SubjectCode { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public int ListingCount { get; set; }
    public int ReservationCount { get; set; }
}