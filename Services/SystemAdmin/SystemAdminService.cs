using System.Text;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Unimart.Data;
using Unimart.Models;
using Unimart.Models.Enums;
using Unimart.Models.SystemAdmin;

namespace Unimart.Services.SystemAdmin;

public class SystemAdminService : ISystemAdminService
{
    private readonly UnimartDbContext _context;

    public SystemAdminService(UnimartDbContext context)
    {
        _context = context;
    }

    public async Task<SystemAdminDashboardViewModel> GetDashboardAsync(
        string activeTab,
        string? userSearch,
        UserRole? roleFilter,
        string? reportStatus,
        string reportDataset = "audit",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null)
    {
        var allUsers = await _context.Users.OrderByDescending(u => u.CreatedAt).ToListAsync();
        var allItems = await _context.AcademicItems.Include(i => i.Owner).OrderByDescending(i => i.CreatedAt).ToListAsync();
        var allReservations = await _context.Reservations.ToListAsync();

        var filteredUsers = allUsers.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(userSearch))
        {
            var term = userSearch.Trim();
            filteredUsers = filteredUsers.Where(u =>
                u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                u.DwccEmail.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        if (roleFilter.HasValue)
        {
            filteredUsers = filteredUsers.Where(u => u.Role == roleFilter.Value);
        }

        var reportsQuery = _context.ListingReports
            .Include(r => r.Item)
                .ThenInclude(i => i!.Owner)
            .Include(r => r.Reporter)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(reportStatus))
        {
            reportsQuery = reportsQuery.Where(r => r.Status == reportStatus);
        }

        var reports = await reportsQuery
            .OrderByDescending(r => r.ReportedAt)
            .ToListAsync();

        var categories = await _context.AcademicCategories
            .OrderBy(c => c.Department)
            .ThenBy(c => c.SubjectCode)
            .ToListAsync();

        var auditLogs = await _context.SystemAuditLogs
            .Include(l => l.AdminUser)
            .OrderByDescending(l => l.CreatedAt)
            .Take(100)
            .ToListAsync();

        var topSubjects = allItems
            .GroupBy(i => new { i.SubjectCode, i.Department })
            .Select(g => new SubjectDemandSummary
            {
                SubjectCode = g.Key.SubjectCode,
                Department = g.Key.Department,
                ListingCount = g.Count(),
                ReservationCount = allReservations.Count(r => g.Any(item => item.Id == r.ItemId))
            })
            .OrderByDescending(s => s.ListingCount + s.ReservationCount)
            .Take(6)
            .ToList();

        string normalizedDataset = reportDataset?.ToLowerInvariant() switch
        {
            "users" => "users",
            "listings" => "listings",
            _ => "audit"
        };

        var filteredAuditReport = FilterAuditLogs(auditLogs, reportStartDate, reportEndDate);
        var filteredUsersReport = FilterUsers(allUsers, reportStartDate, reportEndDate);
        var filteredListingsReport = FilterListings(allItems, reportDepartment, reportStartDate, reportEndDate);

        int reportRowCount = normalizedDataset switch
        {
            "users" => filteredUsersReport.Count,
            "listings" => filteredListingsReport.Count,
            _ => filteredAuditReport.Count
        };

        var availableDepartments = categories
            .Select(c => c.Department)
            .Concat(allItems.Select(i => i.Department))
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        return new SystemAdminDashboardViewModel
        {
            ActiveTab = string.IsNullOrWhiteSpace(activeTab) ? "overview" : activeTab,
            UserSearch = userSearch,
            RoleFilter = roleFilter,
            ReportStatusFilter = reportStatus,
            ReportDataset = normalizedDataset,
            ReportDepartment = reportDepartment,
            ReportStartDate = reportStartDate,
            ReportEndDate = reportEndDate,
            ReportRowCount = reportRowCount,
            AvailableDepartments = availableDepartments,
            TotalUsers = allUsers.Count,
            VerifiedUsers = allUsers.Count(u => u.IsEmailVerified),
            ActiveUsers = allUsers.Count(u => u.IsActive),
            StudentCount = allUsers.Count(u => u.Role == UserRole.Student),
            BookstoreAdminCount = allUsers.Count(u => u.Role == UserRole.BookstoreAdmin),
            SystemAdminCount = allUsers.Count(u => u.Role == UserRole.SystemAdmin),
            TotalListings = allItems.Count,
            AvailableListings = allItems.Count(i => i.IsAvailable),
            SaleListingsCount = allItems.Count(i => !i.IsInstitutionalStoreItem && i.TransactionType == TransactionType.Sale),
            RentListingsCount = allItems.Count(i => !i.IsInstitutionalStoreItem && i.TransactionType == TransactionType.Rent),
            DonationListingsCount = allItems.Count(i => !i.IsInstitutionalStoreItem && i.TransactionType == TransactionType.Donation),
            StoreListingsCount = allItems.Count(i => i.IsInstitutionalStoreItem),
            TotalReservations = allReservations.Count,
            PendingReportsCount = await _context.ListingReports.CountAsync(r => r.Status == "Pending"),
            TopSubjects = topSubjects,
            Users = filteredUsers.ToList(),
            Reports = reports,
            Listings = allItems,
            Categories = categories,
            AuditLogs = auditLogs,
            FilteredAuditReport = filteredAuditReport,
            FilteredUsersReport = filteredUsersReport,
            FilteredListingsReport = filteredListingsReport
        };
    }

    public async Task<(bool Success, string Message)> UpdateUserRoleAsync(int adminUserId, int targetUserId, UserRole newRole)
    {
        var user = await _context.Users.FindAsync(targetUserId);
        if (user == null) return (false, "User account not found.");

        if (user.Role == UserRole.SystemAdmin)
            return (false, "The primary System Administrator account cannot be modified.");

        if (newRole == UserRole.SystemAdmin)
            return (false, "Only one System Administrator account is permitted on the platform.");

        var oldRole = user.Role;
        user.Role = newRole;
        await _context.SaveChangesAsync();

        await LogAsync(adminUserId, "UpdateUserRole", "User", user.Id,
            $"Changed role for {user.DwccEmail} from {oldRole} to {newRole}.");
        await _context.SaveChangesAsync();

        return (true, $"Updated {user.FullName}'s role to {newRole}.");
    }

    public async Task<(bool Success, string Message)> ToggleUserStatusAsync(int adminUserId, int targetUserId)
    {
        var user = await _context.Users.FindAsync(targetUserId);
        if (user == null) return (false, "User account not found.");

        if (user.Role == UserRole.SystemAdmin)
            return (false, "The primary System Administrator account cannot be suspended or modified.");

        user.IsActive = !user.IsActive;
        await _context.SaveChangesAsync();

        var statusText = user.IsActive ? "Activated" : "Suspended";
        await LogAsync(adminUserId, $"{statusText}User", "User", user.Id,
            $"{statusText} account {user.DwccEmail}.");
        await _context.SaveChangesAsync();

        return (true, $"{statusText} {user.FullName}'s account.");
    }

    public async Task<(bool Success, string Message)> ToggleEmailVerificationAsync(int adminUserId, int targetUserId)
    {
        var user = await _context.Users.FindAsync(targetUserId);
        if (user == null) return (false, "User account not found.");

        if (user.Role == UserRole.SystemAdmin)
            return (false, "The primary System Administrator account cannot be modified.");

        user.IsEmailVerified = !user.IsEmailVerified;
        await _context.SaveChangesAsync();

        var state = user.IsEmailVerified ? "Verified" : "Unverified";
        await LogAsync(adminUserId, "OverrideEmailVerification", "User", user.Id,
            $"Marked {user.DwccEmail} as {state}.");
        await _context.SaveChangesAsync();

        return (true, $"Updated verification status for {user.FullName} to {state}.");
    }

    public async Task<(bool Success, string Message)> ModerateReportAsync(
        int adminId,
        int reportId,
        string resolution,
        bool hideOrRemoveItem,
        string? adminNotes)
    {
        var report = await _context.ListingReports
            .Include(r => r.Item)
            .FirstOrDefaultAsync(r => r.Id == reportId);

        if (report == null)
            return (false, "Moderation report not found.");

        report.Status = resolution;
        report.AdminNotes = adminNotes?.Trim();
        report.ResolvedAt = DateTime.UtcNow;

        if (hideOrRemoveItem && report.Item != null)
        {
            report.Item.IsAvailable = false;
        }

        await LogAsync(adminId, "ReportModerated", "ListingReport", report.Id,
            $"Marked report #{report.Id} as {resolution}" + (hideOrRemoveItem ? " and deactivated the reported listing." : "."));
        await _context.SaveChangesAsync();

        return (true, $"Report #{report.Id} marked as {resolution}.");
    }

    public async Task<(bool Success, string Message)> ToggleListingAvailabilityAsync(int adminId, int itemId)
    {
        var item = await _context.AcademicItems.FindAsync(itemId);
        if (item == null)
            return (false, "Listing not found.");

        item.IsAvailable = !item.IsAvailable;
        var state = item.IsAvailable ? "Restored" : "Deactivated";

        await LogAsync(adminId, $"Listing{state}", "AcademicItem", item.Id,
            $"{state} listing '{item.Title}' ({item.SubjectCode}).");
        await _context.SaveChangesAsync();

        return (true, $"{state} listing '{item.Title}'.");
    }

    public async Task<(bool Success, string Message)> DeleteListingAsync(int adminId, int itemId)
    {
        var item = await _context.AcademicItems.FindAsync(itemId);
        if (item == null)
            return (false, "Listing not found.");

        var title = item.Title;
        var subject = item.SubjectCode;
        _context.AcademicItems.Remove(item);

        await LogAsync(adminId, "ListingRemoved", "AcademicItem", itemId,
            $"Permanently deleted listing '{title}' ({subject}).");
        await _context.SaveChangesAsync();

        return (true, $"Removed listing '{title}'.");
    }

    public async Task<(bool Success, string Message)> AddCategoryAsync(
        int adminId,
        string department,
        string subjectCode,
        string subjectTitle)
    {
        if (string.IsNullOrWhiteSpace(department) || string.IsNullOrWhiteSpace(subjectCode) || string.IsNullOrWhiteSpace(subjectTitle))
            return (false, "Department, Subject Code, and Subject Title are all required.");

        var normalizedDept = department.Trim();
        var normalizedCode = subjectCode.Trim().ToUpperInvariant();
        var normalizedTitle = subjectTitle.Trim();

        bool exists = await _context.AcademicCategories.AnyAsync(c =>
            c.Department == normalizedDept && c.SubjectCode == normalizedCode);

        if (exists)
            return (false, $"Subject code {normalizedCode} already exists under {normalizedDept}.");

        var category = new AcademicCategory
        {
            Department = normalizedDept,
            SubjectCode = normalizedCode,
            SubjectTitle = normalizedTitle,
            IsActive = true
        };

        _context.AcademicCategories.Add(category);
        await _context.SaveChangesAsync();

        await LogAsync(adminId, "CategoryAdded", "AcademicCategory", category.Id,
            $"Added subject {normalizedCode} ({normalizedTitle}) under {normalizedDept}.");
        await _context.SaveChangesAsync();

        return (true, $"Added {normalizedCode} - {normalizedTitle}.");
    }

    public async Task<(bool Success, string Message)> UpdateCategoryAsync(
        int adminId,
        int categoryId,
        string department,
        string subjectCode,
        string subjectTitle)
    {
        if (string.IsNullOrWhiteSpace(department) || string.IsNullOrWhiteSpace(subjectCode) || string.IsNullOrWhiteSpace(subjectTitle))
            return (false, "Department, Subject Code, and Subject Title are all required.");

        var category = await _context.AcademicCategories.FindAsync(categoryId);
        if (category == null)
            return (false, "Academic category not found.");

        var normalizedDept = department.Trim();
        var normalizedCode = subjectCode.Trim().ToUpperInvariant();
        var normalizedTitle = subjectTitle.Trim();

        bool duplicateExists = await _context.AcademicCategories.AnyAsync(c =>
            c.Id != categoryId &&
            c.Department == normalizedDept &&
            c.SubjectCode == normalizedCode);

        if (duplicateExists)
            return (false, $"Another entry with subject code {normalizedCode} already exists under {normalizedDept}.");

        var oldSummary = $"{category.SubjectCode} - {category.SubjectTitle} ({category.Department})";

        category.Department = normalizedDept;
        category.SubjectCode = normalizedCode;
        category.SubjectTitle = normalizedTitle;

        await LogAsync(adminId, "CategoryUpdated", "AcademicCategory", category.Id,
            $"Updated category from '{oldSummary}' to '{normalizedCode} - {normalizedTitle} ({normalizedDept})'.");
        await _context.SaveChangesAsync();

        return (true, $"Updated {normalizedCode} - {normalizedTitle}.");
    }

    public async Task<(bool Success, string Message)> ToggleCategoryStatusAsync(int adminId, int categoryId)
    {
        var category = await _context.AcademicCategories.FindAsync(categoryId);
        if (category == null)
            return (false, "Category entry not found.");

        category.IsActive = !category.IsActive;
        var state = category.IsActive ? "Enabled" : "Disabled";

        await LogAsync(adminId, $"Category{state}", "AcademicCategory", category.Id,
            $"{state} subject {category.SubjectCode} ({category.Department}).");
        await _context.SaveChangesAsync();

        return (true, $"{state} {category.SubjectCode}.");
    }

    public async Task<(string FileName, string ContentType, byte[] Content)> ExportFilteredReportAsync(
        int adminId,
        string reportDataset,
        string format,
        string? department,
        DateTime? startDate,
        DateTime? endDate)
    {
        string dataset = reportDataset?.ToLowerInvariant() switch
        {
            "users" => "users",
            "listings" => "listings",
            _ => "audit"
        };
        bool isPdf = string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase);
        string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmm");

        await LogAsync(adminId, "ReportExported", "SystemReport", null,
            $"Exported {format.ToUpperInvariant()} report ({dataset}).");
        await _context.SaveChangesAsync();

        if (dataset == "users")
        {
            var allUsers = await _context.Users.ToListAsync();
            var filteredUsers = FilterUsers(allUsers, startDate, endDate);

            if (isPdf)
                return ($"Unimart_Users_Report_{timestamp}.pdf", "application/pdf", BuildUsersPdf(filteredUsers, startDate, endDate));

            return ($"Unimart_Users_Report_{timestamp}.csv", "text/csv; charset=utf-8", BuildUsersCsv(filteredUsers, startDate, endDate));
        }

        if (dataset == "listings")
        {
            var allItems = await _context.AcademicItems.Include(i => i.Owner).ToListAsync();
            var filteredItems = FilterListings(allItems, department, startDate, endDate);

            if (isPdf)
                return ($"Unimart_Listings_Report_{timestamp}.pdf", "application/pdf", BuildListingsPdf(filteredItems, department, startDate, endDate));

            return ($"Unimart_Listings_Report_{timestamp}.csv", "text/csv; charset=utf-8", BuildListingsCsv(filteredItems, department, startDate, endDate));
        }

        var allLogs = await _context.SystemAuditLogs.Include(l => l.AdminUser).ToListAsync();
        var filteredLogs = FilterAuditLogs(allLogs, startDate, endDate);

        if (isPdf)
            return ($"Unimart_AuditLogs_Report_{timestamp}.pdf", "application/pdf", BuildAuditPdf(filteredLogs, startDate, endDate));

        return ($"Unimart_AuditLogs_Report_{timestamp}.csv", "text/csv; charset=utf-8", BuildAuditCsv(filteredLogs, startDate, endDate));
    }

    // =========================================================================
    // REPORT FILTER HELPERS
    // =========================================================================
    private static List<SystemAuditLog> FilterAuditLogs(
        IEnumerable<SystemAuditLog> logs,
        DateTime? startDate,
        DateTime? endDate)
    {
        var query = logs;
        if (startDate.HasValue)
            query = query.Where(l => l.CreatedAt.Date >= startDate.Value.Date);
        if (endDate.HasValue)
            query = query.Where(l => l.CreatedAt.Date <= endDate.Value.Date);

        return query.OrderByDescending(l => l.CreatedAt).ToList();
    }

    private static List<User> FilterUsers(
        IEnumerable<User> users,
        DateTime? startDate,
        DateTime? endDate)
    {
        var query = users;
        if (startDate.HasValue)
            query = query.Where(u => u.CreatedAt.Date >= startDate.Value.Date);
        if (endDate.HasValue)
            query = query.Where(u => u.CreatedAt.Date <= endDate.Value.Date);

        return query.OrderByDescending(u => u.CreatedAt).ToList();
    }

    private static List<AcademicItem> FilterListings(
        IEnumerable<AcademicItem> items,
        string? department,
        DateTime? startDate,
        DateTime? endDate)
    {
        var query = items;
        if (!string.IsNullOrWhiteSpace(department))
            query = query.Where(i => i.Department.Equals(department.Trim(), StringComparison.OrdinalIgnoreCase));
        if (startDate.HasValue)
            query = query.Where(i => i.CreatedAt.Date >= startDate.Value.Date);
        if (endDate.HasValue)
            query = query.Where(i => i.CreatedAt.Date <= endDate.Value.Date);

        return query.OrderByDescending(i => i.CreatedAt).ToList();
    }

    // =========================================================================
    // MINIMALIST CSV BUILDERS
    // =========================================================================
    private static byte[] BuildAuditCsv(List<SystemAuditLog> logs, DateTime? startDate, DateTime? endDate)
    {
        var sb = new StringBuilder();
        string dateLabel = $"{(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} — {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

        sb.AppendLine("\"UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.\"");
        sb.AppendLine("\"System Administration — Governance & Audit Trail Report\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine($"\"Scope\",\"All Governance Events  |  {Escape(dateLabel)}\"");
        sb.AppendLine($"\"Generated\",\"{DateTime.Now:MMM dd, yyyy · hh:mm tt}\"");
        sb.AppendLine();

        sb.AppendLine("Log ID,Timestamp,Administrator,Action,Target Entity,Target ID,Description");
        foreach (var l in logs)
        {
            sb.AppendLine($"{l.Id},\"{l.CreatedAt:yyyy-MM-dd HH:mm}\",\"{Escape(l.AdminUser?.DwccEmail ?? "System")}\",\"{Escape(l.Action)}\",\"{Escape(l.TargetEntity)}\",{l.TargetEntityId?.ToString() ?? ""},\"{Escape(l.Description)}\"");
        }

        sb.AppendLine();
        sb.AppendLine($"\"TOTAL\",\"{logs.Count} Audit Entries\",\"\",\"\",\"\",\"\",\"\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine("\"Unimart DWCC System Administration Portal\"");
        return ToUtf8CsvBytes(sb.ToString());
    }

    private static byte[] BuildUsersCsv(List<User> users, DateTime? startDate, DateTime? endDate)
    {
        var sb = new StringBuilder();
        string dateLabel = $"{(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} — {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

        sb.AppendLine("\"UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.\"");
        sb.AppendLine("\"System Administration — Registered DWCC Accounts Report\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine($"\"Scope\",\"All Roles  |  {Escape(dateLabel)}\"");
        sb.AppendLine($"\"Generated\",\"{DateTime.Now:MMM dd, yyyy · hh:mm tt}\"");
        sb.AppendLine();

        sb.AppendLine("User ID,Full Name,DWCC Email,Role,Email Verified,Account Status,Registered Date");
        foreach (var u in users)
        {
            sb.AppendLine($"{u.Id},\"{Escape(u.FullName)}\",\"{Escape(u.DwccEmail)}\",{u.Role},{(u.IsEmailVerified ? "Verified" : "Unverified")},{(u.IsActive ? "Active" : "Suspended")},\"{u.CreatedAt:yyyy-MM-dd}\"");
        }

        sb.AppendLine();
        sb.AppendLine($"\"TOTAL\",\"{users.Count} Registered Accounts\",\"\",\"\",\"\",\"\",\"\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine("\"Unimart DWCC System Administration Portal\"");
        return ToUtf8CsvBytes(sb.ToString());
    }

    private static byte[] BuildListingsCsv(List<AcademicItem> items, string? department, DateTime? startDate, DateTime? endDate)
    {
        var sb = new StringBuilder();
        string deptLabel = string.IsNullOrWhiteSpace(department) ? "All DWCC Schools" : department;
        string dateLabel = $"{(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} — {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

        sb.AppendLine("\"UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.\"");
        sb.AppendLine("\"System Administration — Marketplace & Store Listings Report\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine($"\"Scope\",\"{Escape(deptLabel)}  |  {Escape(dateLabel)}\"");
        sb.AppendLine($"\"Generated\",\"{DateTime.Now:MMM dd, yyyy · hh:mm tt}\"");
        sb.AppendLine();

        sb.AppendLine("Item ID,Title,Subject Code,Department,Type,Condition,Price (PHP),Qty,Source,Status,Owner Email");
        foreach (var i in items)
        {
            string source = i.IsInstitutionalStoreItem ? "Bookstore" : "Peer Student";
            string status = i.IsAvailable ? "Available" : "Hidden / Claimed";
            sb.AppendLine($"{i.Id},\"{Escape(i.Title)}\",\"{Escape(i.SubjectCode)}\",\"{Escape(i.Department)}\",{i.TransactionType},{i.Condition},{i.Price:F2},{i.Quantity},\"{source}\",\"{status}\",\"{Escape(i.Owner?.DwccEmail ?? "N/A")}\"");
        }

        sb.AppendLine();
        sb.AppendLine($"\"TOTAL\",\"{items.Count} Catalog Listings\",\"\",\"\",\"\",\"\",{items.Sum(x => x.Price):F2},{items.Sum(x => x.Quantity)},\"\",\"\",\"\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine("\"Unimart DWCC System Administration Portal\"");
        return ToUtf8CsvBytes(sb.ToString());
    }

    // =========================================================================
    // QUESTPDF BUILDERS (#2F6B3F DWCC Branding)
    // =========================================================================
    private static byte[] BuildAuditPdf(List<SystemAuditLog> logs, DateTime? startDate, DateTime? endDate)
    {
        string filterSummary = $"Date Range: {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} to {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#1F2933"));

                page.Header().Column(col =>
                {
                    col.Item().Background("#2F6B3F").Padding(14).Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text("UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.").FontSize(8).Bold().FontColor("#D9ECE0");
                            left.Item().Text("System Administration — Governance & Audit Trail Report").FontSize(14).Bold().FontColor("#FFFFFF");
                        });
                        row.ConstantItem(150).AlignRight().AlignMiddle().Text($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}").FontSize(8).FontColor("#FFFFFF");
                    });
                    col.Item().PaddingTop(8).PaddingBottom(6).Text(filterSummary).FontSize(8.5f).FontColor("#52606D");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(85);
                        columns.RelativeColumn(2);
                        columns.ConstantColumn(105);
                        columns.ConstantColumn(90);
                        columns.RelativeColumn(3.5f);
                    });

                    table.Header(header =>
                    {
                        foreach (var h in new[] { "Timestamp", "Administrator", "Action", "Target", "Details" })
                            header.Cell().Background("#EBF4EE").BorderBottom(1).BorderColor("#2F6B3F").Padding(6).Text(h).Bold().FontColor("#1F4B2C");
                    });

                    foreach (var l in logs)
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(l.CreatedAt.ToString("MMM dd, yyyy HH:mm"));
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(l.AdminUser?.DwccEmail ?? "System");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(l.Action).Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text($"{l.TargetEntity} {(l.TargetEntityId.HasValue ? $"#{l.TargetEntityId}" : "")}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(l.Description);
                    }

                    table.Cell().ColumnSpan(5).Background("#F6F9F7").Padding(6).Text($"TOTAL: {logs.Count} governance & audit records").Bold().FontColor("#2F6B3F");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Unimart DWCC System Administration · Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static byte[] BuildUsersPdf(List<User> users, DateTime? startDate, DateTime? endDate)
    {
        string filterSummary = $"Date Range: {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} to {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#1F2933"));

                page.Header().Column(col =>
                {
                    col.Item().Background("#2F6B3F").Padding(14).Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text("UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.").FontSize(8).Bold().FontColor("#D9ECE0");
                            left.Item().Text("System Administration — Registered DWCC Accounts Report").FontSize(14).Bold().FontColor("#FFFFFF");
                        });
                        row.ConstantItem(150).AlignRight().AlignMiddle().Text($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}").FontSize(8).FontColor("#FFFFFF");
                    });
                    col.Item().PaddingTop(8).PaddingBottom(6).Text(filterSummary).FontSize(8.5f).FontColor("#52606D");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2.2f);
                        columns.RelativeColumn(2.5f);
                        columns.ConstantColumn(95);
                        columns.ConstantColumn(80);
                        columns.ConstantColumn(75);
                        columns.ConstantColumn(80);
                    });

                    table.Header(header =>
                    {
                        foreach (var h in new[] { "Full Name", "DWCC Email", "Role", "Verification", "Status", "Registered" })
                            header.Cell().Background("#EBF4EE").BorderBottom(1).BorderColor("#2F6B3F").Padding(6).Text(h).Bold().FontColor("#1F4B2C");
                    });

                    foreach (var u in users)
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(u.FullName).Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(u.DwccEmail);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(u.Role.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(u.IsEmailVerified ? "Verified" : "Pending");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(u.IsActive ? "Active" : "Suspended");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(u.CreatedAt.ToString("MMM dd, yyyy"));
                    }

                    table.Cell().ColumnSpan(6).Background("#F6F9F7").Padding(6).Text($"TOTAL: {users.Count} registered DWCC accounts").Bold().FontColor("#2F6B3F");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Unimart DWCC System Administration · Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static byte[] BuildListingsPdf(List<AcademicItem> items, string? department, DateTime? startDate, DateTime? endDate)
    {
        string filterSummary = $"School/Dept: {(string.IsNullOrWhiteSpace(department) ? "All DWCC Schools" : department)} | Date Range: {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} to {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#1F2933"));

                page.Header().Column(col =>
                {
                    col.Item().Background("#2F6B3F").Padding(14).Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text("UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.").FontSize(8).Bold().FontColor("#D9ECE0");
                            left.Item().Text("System Administration — Marketplace & Store Listings Report").FontSize(14).Bold().FontColor("#FFFFFF");
                        });
                        row.ConstantItem(150).AlignRight().AlignMiddle().Text($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}").FontSize(8).FontColor("#FFFFFF");
                    });
                    col.Item().PaddingTop(8).PaddingBottom(6).Text(filterSummary).FontSize(8.5f).FontColor("#52606D");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(62);
                        columns.RelativeColumn(2.5f);
                        columns.RelativeColumn(2.2f);
                        columns.ConstantColumn(65);
                        columns.ConstantColumn(68);
                        columns.ConstantColumn(42);
                        columns.ConstantColumn(75);
                    });

                    table.Header(header =>
                    {
                        foreach (var h in new[] { "Tag", "Title", "School / Dept", "Type", "Price", "Qty", "Source" })
                            header.Cell().Background("#EBF4EE").BorderBottom(1).BorderColor("#2F6B3F").Padding(6).Text(h).Bold().FontColor("#1F4B2C");
                    });

                    foreach (var i in items)
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.SubjectCode).Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.Title);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.Department);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.TransactionType.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text($"PHP {i.Price:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text(i.Quantity.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.IsInstitutionalStoreItem ? "Bookstore" : "Peer");
                    }

                    table.Cell().ColumnSpan(7).Background("#F6F9F7").Padding(6).Text($"TOTAL: {items.Count} marketplace & store listings").Bold().FontColor("#2F6B3F");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Unimart DWCC System Administration · Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private async Task LogAsync(int adminId, string action, string entity, int? entityId, string description)
    {
        _context.SystemAuditLogs.Add(new SystemAuditLog
        {
            AdminUserId = adminId,
            Action = action,
            TargetEntity = entity,
            TargetEntityId = entityId,
            Description = description,
            CreatedAt = DateTime.UtcNow
        });
        await Task.CompletedTask;
    }

    private static string Escape(string input) => input.Replace("\"", "\"\"");

    private static byte[] ToUtf8CsvBytes(string csvText)
    {
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(csvText);
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }
}