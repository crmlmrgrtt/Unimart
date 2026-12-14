using System.Text;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Unimart.Data;
using Unimart.Models;
using Unimart.Models.BookstoreAdmin;
using Unimart.Models.Enums;

namespace Unimart.Services.BookstoreAdmin;

public class BookstoreInventoryService : IBookstoreInventoryService
{
    private readonly UnimartDbContext _context;
    private const int LowStockThreshold = 5;

    public BookstoreInventoryService(UnimartDbContext context)
    {
        _context = context;
    }

    public async Task<BookstoreInventoryViewModel> GetDashboardAsync(
        string activeTab,
        string? searchTerm,
        string? stockFilter,
        string? stubSearch,
        ReservationStatus? statusFilter,
        string reportType = "sales",
        string? reportDepartment = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null,
        string? reportStockStatus = null)
    {
        var allStoreItems = await _context.AcademicItems
            .Where(i => i.IsInstitutionalStoreItem)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();

        var filteredItems = allStoreItems.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            filteredItems = filteredItems.Where(i =>
                i.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                i.SubjectCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                i.Department.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (stockFilter == "low")
            filteredItems = filteredItems.Where(i => i.Quantity > 0 && i.Quantity <= LowStockThreshold);
        else if (stockFilter == "out")
            filteredItems = filteredItems.Where(i => i.Quantity == 0);

        var allStoreReservations = await _context.Reservations
            .Include(r => r.Item)
            .Include(r => r.Requester)
            .Where(r => r.Item != null && r.Item.IsInstitutionalStoreItem)
            .OrderByDescending(r => r.ReservedAt)
            .ToListAsync();

        var filteredReservations = allStoreReservations.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(stubSearch))
        {
            var code = stubSearch.Trim();
            filteredReservations = filteredReservations.Where(r =>
                r.ClaimStubCode.Contains(code, StringComparison.OrdinalIgnoreCase) ||
                (r.Requester != null && (
                    r.Requester.FullName.Contains(code, StringComparison.OrdinalIgnoreCase) ||
                    r.Requester.DwccEmail.Contains(code, StringComparison.OrdinalIgnoreCase))));
        }

        if (statusFilter.HasValue)
            filteredReservations = filteredReservations.Where(r => r.Status == statusFilter.Value);

        var activeCategories = await _context.AcademicCategories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Department)
            .ThenBy(c => c.SubjectCode)
            .ToListAsync();

        var departments = activeCategories
            .Select(c => c.Department)
            .Concat(allStoreItems.Select(i => i.Department))
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        // Build Filtered Report Data
        string normalizedReportType = reportType == "inventory" ? "inventory" : "sales";
        var filteredSalesReport = FilterSalesData(allStoreReservations, reportDepartment, reportStartDate, reportEndDate);
        var filteredInventoryReport = FilterInventoryData(allStoreItems, reportDepartment, reportStockStatus);

        int reportRowCount = normalizedReportType == "inventory"
            ? filteredInventoryReport.Count
            : filteredSalesReport.Count;

        int reportTotalUnits = normalizedReportType == "inventory"
            ? filteredInventoryReport.Sum(i => i.Quantity)
            : filteredSalesReport.Sum(r => r.QuantityReserved);

        decimal reportTotalAmount = normalizedReportType == "inventory"
            ? filteredInventoryReport.Sum(i => i.Price * i.Quantity)
            : filteredSalesReport.Sum(r => (r.Item?.Price ?? 0m) * r.QuantityReserved);

        return new BookstoreInventoryViewModel
        {
            ActiveTab = string.IsNullOrWhiteSpace(activeTab) ? "inventory" : activeTab,
            SearchTerm = searchTerm,
            StockFilter = stockFilter,
            StubSearch = stubSearch,
            StatusFilter = statusFilter,
            ReportType = normalizedReportType,
            ReportDepartment = reportDepartment,
            ReportStartDate = reportStartDate,
            ReportEndDate = reportEndDate,
            ReportStockStatus = reportStockStatus,
            TotalProducts = allStoreItems.Count,
            TotalUnitsInStock = allStoreItems.Sum(i => i.Quantity),
            LowStockCount = allStoreItems.Count(i => i.Quantity <= LowStockThreshold),
            PendingPickupsCount = allStoreReservations.Count(r => r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed),
            FulfilledPickupsCount = allStoreReservations.Count(r => r.Status == ReservationStatus.Completed),
            ReportRowCount = reportRowCount,
            ReportTotalUnits = reportTotalUnits,
            ReportTotalAmount = reportTotalAmount,
            StoreItems = filteredItems.ToList(),
            StoreReservations = filteredReservations.ToList(),
            ActiveCategories = activeCategories,
            AvailableDepartments = departments,
            FilteredSalesReport = filteredSalesReport,
            FilteredInventoryReport = filteredInventoryReport
        };
    }

    private static List<Reservation> FilterSalesData(
        IEnumerable<Reservation> allStoreReservations,
        string? department,
        DateTime? startDate,
        DateTime? endDate)
    {
        var query = allStoreReservations
            .Where(r => r.Item != null && r.Status == ReservationStatus.Completed);

        if (!string.IsNullOrWhiteSpace(department))
            query = query.Where(r => r.Item!.Department.Equals(department.Trim(), StringComparison.OrdinalIgnoreCase));

        if (startDate.HasValue)
        {
            var startUtc = startDate.Value.Date;
            query = query.Where(r => (r.ClaimedAt ?? r.ReservedAt).Date >= startUtc);
        }

        if (endDate.HasValue)
        {
            var endUtc = endDate.Value.Date;
            query = query.Where(r => (r.ClaimedAt ?? r.ReservedAt).Date <= endUtc);
        }

        return query.OrderByDescending(r => r.ClaimedAt ?? r.ReservedAt).ToList();
    }

    private static List<AcademicItem> FilterInventoryData(
        IEnumerable<AcademicItem> allStoreItems,
        string? department,
        string? stockStatus)
    {
        var query = allStoreItems;

        if (!string.IsNullOrWhiteSpace(department))
            query = query.Where(i => i.Department.Equals(department.Trim(), StringComparison.OrdinalIgnoreCase));

        if (stockStatus == "low")
            query = query.Where(i => i.Quantity > 0 && i.Quantity <= LowStockThreshold);
        else if (stockStatus == "out")
            query = query.Where(i => i.Quantity == 0);
        else if (stockStatus == "instock")
            query = query.Where(i => i.Quantity > LowStockThreshold);

        return query.OrderBy(i => i.Department).ThenBy(i => i.Title).ToList();
    }

    public async Task<(bool Success, string Message)> AddStoreItemAsync(int bookstoreAdminId, StoreItemFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.SubjectCode) || string.IsNullOrWhiteSpace(model.Department))
            return (false, "Title, Subject Code, and Department are required.");

        var item = new AcademicItem
        {
            Title = model.Title.Trim(),
            Description = model.Description?.Trim() ?? string.Empty,
            SubjectCode = model.SubjectCode.Trim().ToUpperInvariant(),
            Department = model.Department.Trim(),
            TransactionType = TransactionType.Sale,
            Condition = ItemCondition.BrandNew,
            Price = model.Price,
            Quantity = model.Quantity,
            IsInstitutionalStoreItem = true,
            IsAvailable = model.Quantity > 0 && model.IsAvailable,
            OwnerId = bookstoreAdminId,
            CreatedAt = DateTime.UtcNow
        };

        _context.AcademicItems.Add(item);
        await _context.SaveChangesAsync();

        return (true, $"Added '{item.Title}' ({item.Quantity} in stock) to the DWCC Bookstore catalog.");
    }

    public async Task<(bool Success, string Message)> UpdateStoreItemAsync(int bookstoreAdminId, StoreItemFormViewModel model)
    {
        var item = await _context.AcademicItems
            .FirstOrDefaultAsync(i => i.Id == model.Id && i.IsInstitutionalStoreItem);

        if (item == null)
            return (false, "Official store item not found.");

        item.Title = model.Title.Trim();
        item.Description = model.Description?.Trim() ?? string.Empty;
        item.SubjectCode = model.SubjectCode.Trim().ToUpperInvariant();
        item.Department = model.Department.Trim();
        item.Price = model.Price;
        item.Quantity = model.Quantity;
        item.IsAvailable = model.Quantity > 0 && model.IsAvailable;

        await _context.SaveChangesAsync();
        return (true, $"Updated '{item.Title}'.");
    }

    public async Task<(bool Success, string Message)> AdjustStockAsync(int bookstoreAdminId, int itemId, int delta)
    {
        var item = await _context.AcademicItems
            .FirstOrDefaultAsync(i => i.Id == itemId && i.IsInstitutionalStoreItem);

        if (item == null)
            return (false, "Official store item not found.");

        item.Quantity = Math.Max(0, item.Quantity + delta);
        if (item.Quantity == 0)
            item.IsAvailable = false;
        else if (delta > 0 && !item.IsAvailable)
            item.IsAvailable = true;

        await _context.SaveChangesAsync();
        return (true, $"Updated stock for '{item.Title}' to {item.Quantity} unit(s).");
    }

    public async Task<(bool Success, string Message)> ToggleItemAvailabilityAsync(int bookstoreAdminId, int itemId)
    {
        var item = await _context.AcademicItems
            .FirstOrDefaultAsync(i => i.Id == itemId && i.IsInstitutionalStoreItem);

        if (item == null)
            return (false, "Official store item not found.");

        if (!item.IsAvailable && item.Quantity <= 0)
            return (false, "Cannot publish an item with 0 stock. Restock it first.");

        item.IsAvailable = !item.IsAvailable;
        await _context.SaveChangesAsync();

        var status = item.IsAvailable ? "Published" : "Unlisted";
        return (true, $"{status} '{item.Title}'.");
    }

    public async Task<(bool Success, string Message)> FulfillReservationAsync(int bookstoreAdminId, int reservationId)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Item)
            .Include(r => r.Requester)
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.Item != null && r.Item.IsInstitutionalStoreItem);

        if (reservation == null)
            return (false, "Bookstore reservation stub not found.");

        if (reservation.Status == ReservationStatus.Completed)
            return (false, $"Stub #{reservation.ClaimStubCode} has already been claimed.");

        if (reservation.Status == ReservationStatus.Cancelled || reservation.Status == ReservationStatus.Declined)
            return (false, $"Stub #{reservation.ClaimStubCode} was {reservation.Status.ToString().ToLowerInvariant()} and cannot be fulfilled.");

        if (reservation.Item!.Quantity < reservation.QuantityReserved)
            return (false, $"Insufficient stock for '{reservation.Item.Title}' (Available: {reservation.Item.Quantity}, Requested: {reservation.QuantityReserved}).");

        reservation.Item.Quantity -= reservation.QuantityReserved;
        if (reservation.Item.Quantity == 0)
            reservation.Item.IsAvailable = false;

        reservation.Status = ReservationStatus.Completed;
        reservation.ClaimedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return (true, $"Verified & fulfilled claim stub #{reservation.ClaimStubCode} for {reservation.Requester?.FullName ?? "Student"}.");
    }

    public async Task<(bool Success, string Message)> DeclineReservationAsync(int bookstoreAdminId, int reservationId)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Item)
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.Item != null && r.Item.IsInstitutionalStoreItem);

        if (reservation == null)
            return (false, "Bookstore reservation stub not found.");

        if (reservation.Status == ReservationStatus.Completed)
            return (false, "Completed pickups cannot be declined.");

        if (reservation.Status == ReservationStatus.Cancelled || reservation.Status == ReservationStatus.Declined)
            return (false, $"Stub #{reservation.ClaimStubCode} is already {reservation.Status.ToString().ToLowerInvariant()}.");

        reservation.Status = ReservationStatus.Declined;
        await _context.SaveChangesAsync();

        return (true, $"Declined reservation stub #{reservation.ClaimStubCode}.");
    }

    public async Task<(bool Success, string Message)> CancelReservationAsync(int bookstoreAdminId, int reservationId)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Item)
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.Item != null && r.Item.IsInstitutionalStoreItem);

        if (reservation == null)
            return (false, "Bookstore reservation stub not found.");

        if (reservation.Status == ReservationStatus.Completed)
            return (false, "Completed pickups cannot be cancelled.");

        if (reservation.Status == ReservationStatus.Cancelled || reservation.Status == ReservationStatus.Declined)
            return (false, $"Stub #{reservation.ClaimStubCode} is already {reservation.Status.ToString().ToLowerInvariant()}.");

        reservation.Status = ReservationStatus.Cancelled;
        await _context.SaveChangesAsync();

        return (true, $"Cancelled reservation stub #{reservation.ClaimStubCode}.");
    }

    public async Task<(string FileName, string ContentType, byte[] Content)> ExportFilteredReportAsync(
        string reportType,
        string format,
        string? department,
        DateTime? startDate,
        DateTime? endDate,
        string? stockStatus)
    {
        bool isInventory = string.Equals(reportType, "inventory", StringComparison.OrdinalIgnoreCase);
        bool isPdf = string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase);
        string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmm");

if (isInventory)
        {
            var allItems = await _context.AcademicItems
                .Where(i => i.IsInstitutionalStoreItem)
                .ToListAsync();

            var filteredItems = FilterInventoryData(allItems, department, stockStatus);

            if (isPdf)
            {
                byte[] pdfBytes = GenerateInventoryPdf(filteredItems, department, stockStatus);
                return ($"DWCC_Bookstore_Inventory_{timestamp}.pdf", "application/pdf", pdfBytes);
            }

            byte[] csvBytes = GenerateInventoryCsv(filteredItems, department, stockStatus);
            return ($"DWCC_Bookstore_Inventory_{timestamp}.csv", "text/csv; charset=utf-8", csvBytes);
        }
        else
        {
            var allReservations = await _context.Reservations
                .Include(r => r.Item)
                .Include(r => r.Requester)
                .Where(r => r.Item != null && r.Item.IsInstitutionalStoreItem)
                .ToListAsync();

            var filteredSales = FilterSalesData(allReservations, department, startDate, endDate);

            if (isPdf)
            {
                byte[] pdfBytes = GenerateSalesPdf(filteredSales, department, startDate, endDate);
                return ($"DWCC_Bookstore_Sales_{timestamp}.pdf", "application/pdf", pdfBytes);
            }

            byte[] csvBytes = GenerateSalesCsv(filteredSales, department, startDate, endDate);
            return ($"DWCC_Bookstore_Sales_{timestamp}.csv", "text/csv; charset=utf-8", csvBytes);
        }
    }

// =========================================================================
    // CSV BUILDERS (Minimalist Ledger Header & Footer)
    // =========================================================================
    private static byte[] GenerateInventoryCsv(
        List<AcademicItem> items,
        string? department,
        string? stockStatus)
    {
        var sb = new StringBuilder();

        string deptLabel = string.IsNullOrWhiteSpace(department) ? "All DWCC Schools" : department;
        string stockLabel = stockStatus switch
        {
            "low" => "Low Stock (<= 5)",
            "out" => "Out of Stock (0)",
            "instock" => "In Stock (> 5)",
            _ => "All Stock Levels"
        };

        // Minimalist Header
        sb.AppendLine("\"UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.\"");
        sb.AppendLine("\"Bookstore Inventory & Stock Valuation Report\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine($"\"Scope\",\"{Escape(deptLabel)}  |  {Escape(stockLabel)}\"");
        sb.AppendLine($"\"Generated\",\"{DateTime.Now:MMM dd, yyyy · hh:mm tt}\"");
        sb.AppendLine();

        // Table Header
        sb.AppendLine("Item ID,Title,Subject Code,Department,Unit Price (PHP),Stock Qty,Stock Value (PHP),Status,Published");

        int totalUnits = 0;
        decimal totalValue = 0m;

        foreach (var item in items)
        {
            string status = item.Quantity == 0
                ? "Out of Stock"
                : (item.Quantity <= LowStockThreshold ? "Low Stock" : "In Stock");

            decimal lineValue = item.Price * item.Quantity;
            totalUnits += item.Quantity;
            totalValue += lineValue;

            sb.AppendLine($"{item.Id},\"{Escape(item.Title)}\",\"{Escape(item.SubjectCode)}\",\"{Escape(item.Department)}\",{item.Price:F2},{item.Quantity},{lineValue:F2},\"{status}\",{(item.IsAvailable ? "Yes" : "No")}");
        }

        // Minimalist Footer
        sb.AppendLine();
        sb.AppendLine($"\"TOTAL\",\"{items.Count} Catalog SKUs\",\"\",\"\",\"\",{totalUnits},{totalValue:F2},\"\",\"\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine("\"Unimart DWCC Institutional Bookstore Portal\"");

        return ToUtf8CsvBytes(sb.ToString());
    }

    private static byte[] GenerateSalesCsv(
        List<Reservation> sales,
        string? department,
        DateTime? startDate,
        DateTime? endDate)
    {
        var sb = new StringBuilder();

        string deptLabel = string.IsNullOrWhiteSpace(department) ? "All DWCC Schools" : department;
        string dateLabel = $"{(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} — {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

        // Minimalist Header
        sb.AppendLine("\"UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.\"");
        sb.AppendLine("\"Bookstore Sales & Fulfilled Claim Stubs Report\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine($"\"Scope\",\"{Escape(deptLabel)}  |  {Escape(dateLabel)}\"");
        sb.AppendLine($"\"Generated\",\"{DateTime.Now:MMM dd, yyyy · hh:mm tt}\"");
        sb.AppendLine();

        // Table Header
        sb.AppendLine("Claim Stub,Item Title,Subject Code,Department,Student Name,Student Email,Qty,Unit Price (PHP),Revenue (PHP),Claimed Date");

        int totalUnits = 0;
        decimal totalRevenue = 0m;

        foreach (var sale in sales)
        {
            decimal price = sale.Item!.Price;
            decimal subtotal = price * sale.QuantityReserved;
            totalUnits += sale.QuantityReserved;
            totalRevenue += subtotal;

            sb.AppendLine(
                $"\"#{Escape(sale.ClaimStubCode)}\"," +
                $"\"{Escape(sale.Item.Title)}\"," +
                $"\"{Escape(sale.Item.SubjectCode)}\"," +
                $"\"{Escape(sale.Item.Department)}\"," +
                $"\"{Escape(sale.Requester?.FullName ?? "Student")}\"," +
                $"\"{Escape(sale.Requester?.DwccEmail ?? "")}\"," +
                $"{sale.QuantityReserved}," +
                $"{price:F2}," +
                $"{subtotal:F2}," +
                $"\"{(sale.ClaimedAt ?? sale.ReservedAt):MMM dd, yyyy HH:mm}\"");
        }

        // Minimalist Footer
        sb.AppendLine();
        sb.AppendLine($"\"TOTAL\",\"{sales.Count} Fulfilled Stubs\",\"\",\"\",\"\",\"\",{totalUnits},\"\",{totalRevenue:F2},\"\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine("\"Unimart DWCC Institutional Bookstore Portal\"");

        return ToUtf8CsvBytes(sb.ToString());
    }

    // =========================================================================
    // PDF BUILDERS (QuestPDF - DWCC Botanical Green #2F6B3F)
    // =========================================================================
    private static byte[] GenerateSalesPdf(
        List<Reservation> sales,
        string? department,
        DateTime? startDate,
        DateTime? endDate)
    {
        int totalUnits = sales.Sum(s => s.QuantityReserved);
        decimal totalRevenue = sales.Sum(s => (s.Item?.Price ?? 0m) * s.QuantityReserved);

        string filterSummary = $"School/Dept: {(string.IsNullOrWhiteSpace(department) ? "All DWCC Schools" : department)} | " +
                               $"Date Range: {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} to {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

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
                            left.Item().Text("UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.")
                                .FontSize(8).Bold().FontColor("#D9ECE0");
                            left.Item().Text("Institutional Bookstore — Sales & Fulfilled Claim Stubs Report")
                                .FontSize(14).Bold().FontColor("#FFFFFF");
                        });
                        row.ConstantItem(150).AlignRight().AlignMiddle().Text($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}")
                            .FontSize(8).FontColor("#FFFFFF");
                    });

                    col.Item().PaddingTop(8).PaddingBottom(6).Text(filterSummary).FontSize(8.5f).FontColor("#52606D");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(68);  // Stub
                        columns.RelativeColumn(3);   // Item
                        columns.RelativeColumn(2.2f);// School/Dept
                        columns.RelativeColumn(2);   // Student
                        columns.ConstantColumn(36);  // Qty
                        columns.ConstantColumn(68);  // Unit Price
                        columns.ConstantColumn(74);  // Total
                        columns.ConstantColumn(78);  // Claimed Date
                    });

                    table.Header(header =>
                    {
                        string[] headers = { "Stub Code", "Item Title", "School / Dept", "Student", "Qty", "Unit Price", "Subtotal", "Claimed Date" };
                        foreach (var h in headers)
                        {
                            header.Cell().Background("#EBF4EE").BorderBottom(1).BorderColor("#2F6B3F")
                                .Padding(6).Text(h).Bold().FontColor("#1F4B2C");
                        }
                    });

                    foreach (var s in sales)
                    {
                        decimal price = s.Item?.Price ?? 0m;
                        decimal subtotal = price * s.QuantityReserved;

                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text($"#{s.ClaimStubCode}").Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(s.Item?.Title ?? "");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(s.Item?.Department ?? "");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(s.Requester?.FullName ?? "Student");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text(s.QuantityReserved.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text($"PHP {price:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text($"PHP {subtotal:N2}").Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text((s.ClaimedAt ?? s.ReservedAt).ToString("MMM dd, yyyy"));
                    }

                    // Summary Row
                    table.Cell().ColumnSpan(4).Background("#F6F9F7").Padding(6).Text($"TOTAL ({sales.Count} completed claim stubs)").Bold();
                    table.Cell().Background("#F6F9F7").Padding(6).AlignRight().Text(totalUnits.ToString()).Bold();
                    table.Cell().Background("#F6F9F7").Padding(6).Text("");
                    table.Cell().Background("#F6F9F7").Padding(6).AlignRight().Text($"PHP {totalRevenue:N2}").Bold().FontColor("#2F6B3F");
                    table.Cell().Background("#F6F9F7").Padding(6).Text("");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Unimart DWCC Bookstore Portal · Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static byte[] GenerateInventoryPdf(
        List<AcademicItem> items,
        string? department,
        string? stockStatus)
    {
        int totalUnits = items.Sum(i => i.Quantity);
        decimal totalValuation = items.Sum(i => i.Price * i.Quantity);

        string stockLabel = stockStatus switch
        {
            "low" => "Low Stock (<= 5)",
            "out" => "Out of Stock (0)",
            "instock" => "In Stock (> 5)",
            _ => "All Stock Levels"
        };

        string filterSummary = $"School/Dept: {(string.IsNullOrWhiteSpace(department) ? "All DWCC Schools" : department)} | Stock Filter: {stockLabel}";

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
                            left.Item().Text("UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.")
                                .FontSize(8).Bold().FontColor("#D9ECE0");
                            left.Item().Text("Institutional Bookstore — Inventory & Stock Valuation Report")
                                .FontSize(14).Bold().FontColor("#FFFFFF");
                        });
                        row.ConstantItem(150).AlignRight().AlignMiddle().Text($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}")
                            .FontSize(8).FontColor("#FFFFFF");
                    });

                    col.Item().PaddingTop(8).PaddingBottom(6).Text(filterSummary).FontSize(8.5f).FontColor("#52606D");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(64);  // Subject Code
                        columns.RelativeColumn(3);   // Title
                        columns.RelativeColumn(2.5f);// School/Dept
                        columns.ConstantColumn(72);  // Unit Price
                        columns.ConstantColumn(48);  // Stock Qty
                        columns.ConstantColumn(84);  // Valuation
                        columns.ConstantColumn(78);  // Status
                    });

                    table.Header(header =>
                    {
                        string[] headers = { "Tag", "Item Name", "School / Dept", "Unit Price", "Stock", "Stock Value", "Status" };
                        foreach (var h in headers)
                        {
                            header.Cell().Background("#EBF4EE").BorderBottom(1).BorderColor("#2F6B3F")
                                .Padding(6).Text(h).Bold().FontColor("#1F4B2C");
                        }
                    });

                    foreach (var item in items)
                    {
                        string status = item.Quantity == 0
                            ? "Out of Stock"
                            : (item.Quantity <= LowStockThreshold ? "Low Stock" : "In Stock");
                        decimal value = item.Price * item.Quantity;

                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(item.SubjectCode).Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(item.Title);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(item.Department);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text($"PHP {item.Price:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text(item.Quantity.ToString()).Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text($"PHP {value:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(status);
                    }

                    // Summary Row
                    table.Cell().ColumnSpan(4).Background("#F6F9F7").Padding(6).Text($"TOTAL ({items.Count} catalog)").Bold();
                    table.Cell().Background("#F6F9F7").Padding(6).AlignRight().Text(totalUnits.ToString()).Bold();
                    table.Cell().Background("#F6F9F7").Padding(6).AlignRight().Text($"PHP {totalValuation:N2}").Bold().FontColor("#2F6B3F");
                    table.Cell().Background("#F6F9F7").Padding(6).Text("");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Unimart DWCC Bookstore Portal · Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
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