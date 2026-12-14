using System.Text;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Unimart.Data;
using Unimart.Models;
using Unimart.Models.Enums;
using Unimart.Models.Student;

namespace Unimart.Services;

public class ReservationService : IReservationService
{
    private readonly UnimartDbContext _context;

    public ReservationService(UnimartDbContext context)
    {
        _context = context;
    }

    public async Task<(bool Success, string Message, int? ReservationId)> CreateReservationAsync(
        int requesterId,
        int itemId,
        int quantity,
        string? initialMessage)
    {
        if (quantity <= 0)
            return (false, "Quantity must be at least 1.", null);

        var item = await _context.AcademicItems
            .Include(i => i.Owner)
            .FirstOrDefaultAsync(i => i.Id == itemId);

        if (item == null || !item.IsAvailable || item.Quantity <= 0)
            return (false, "This item is no longer available for reservation.", null);

        if (item.OwnerId == requesterId)
            return (false, "You cannot reserve your own listing.", null);

        if (quantity > item.Quantity)
            return (false, $"Only {item.Quantity} unit(s) currently available.", null);

        var existing = await _context.Reservations
            .FirstOrDefaultAsync(r =>
                r.ItemId == itemId &&
                r.RequesterId == requesterId &&
                (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed));

        if (existing != null)
            return (true, $"You already have active claim stub #{existing.ClaimStubCode}.", existing.Id);

        string stubCode;
        do
        {
            stubCode = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        } while (await _context.Reservations.AnyAsync(r => r.ClaimStubCode == stubCode));

        var reservation = new Reservation
        {
            ClaimStubCode = stubCode,
            ItemId = item.Id,
            RequesterId = requesterId,
            QuantityReserved = quantity,
            Status = ReservationStatus.Pending,
            ReservedAt = DateTime.UtcNow
        };

        _context.Reservations.Add(reservation);
        await _context.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(initialMessage))
        {
            var trimmed = initialMessage.Trim();
            if (trimmed.Length > 1000)
                trimmed = trimmed[..1000];

            _context.Messages.Add(new Message
            {
                ReservationId = reservation.Id,
                SenderId = requesterId,
                Content = trimmed,
                SentAt = DateTime.UtcNow,
                IsRead = false
            });
            await _context.SaveChangesAsync();
        }

        string targetLabel = item.IsInstitutionalStoreItem
            ? "Present this claim stub at the DWCC Bookstore counter."
            : "Coordinate your DWCC campus meetup below.";

        return (true, $"Reserved! Claim stub #{reservation.ClaimStubCode} generated. {targetLabel}", reservation.Id);
    }

    public async Task<MyReservationsViewModel> GetMyReservationsAsync(
        int studentId,
        string activeTab,
        string reportDataset = "outgoing",
        TransactionType? reportTransactionType = null,
        ReservationStatus? reportStatus = null,
        DateTime? reportStartDate = null,
        DateTime? reportEndDate = null)
    {
        var outgoing = await _context.Reservations
            .Include(r => r.Item)
                .ThenInclude(i => i!.Owner)
            .Where(r => r.RequesterId == studentId)
            .OrderByDescending(r => r.ReservedAt)
            .ToListAsync();

        var incoming = await _context.Reservations
            .Include(r => r.Item)
            .Include(r => r.Requester)
            .Where(r => r.Item != null && !r.Item.IsInstitutionalStoreItem && r.Item.OwnerId == studentId)
            .OrderByDescending(r => r.ReservedAt)
            .ToListAsync();

        var myListings = await _context.AcademicItems
            .Where(i => i.OwnerId == studentId && !i.IsInstitutionalStoreItem)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();

        var allReservationIds = outgoing.Select(r => r.Id)
            .Concat(incoming.Select(r => r.Id))
            .Distinct()
            .ToList();

        var unreadCounts = await _context.Messages
            .Where(m => allReservationIds.Contains(m.ReservationId) && m.SenderId != studentId && !m.IsRead)
            .GroupBy(m => m.ReservationId)
            .Select(g => new { ReservationId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ReservationId, x => x.Count);

        string normalizedTab = activeTab switch
        {
            "incoming" => "incoming",
            "reports" => "reports",
            _ => "outgoing"
        };

        string normalizedDataset = reportDataset?.ToLowerInvariant() switch
        {
            "incoming" => "incoming",
            "listings" => "listings",
            _ => "outgoing"
        };

        var filteredOutgoing = FilterReservations(outgoing, reportTransactionType, reportStatus, reportStartDate, reportEndDate);
        var filteredIncoming = FilterReservations(incoming, reportTransactionType, reportStatus, reportStartDate, reportEndDate);
        var filteredListings = FilterStudentListings(myListings, reportTransactionType, reportStartDate, reportEndDate);

        return new MyReservationsViewModel
        {
            ActiveTab = normalizedTab,
            OutgoingReservations = outgoing,
            IncomingReservations = incoming,
            UnreadCountsByReservation = unreadCounts,
            ReportDataset = normalizedDataset,
            ReportTransactionType = reportTransactionType,
            ReportStatus = reportStatus,
            ReportStartDate = reportStartDate,
            ReportEndDate = reportEndDate,
            FilteredOutgoingReport = filteredOutgoing,
            FilteredIncomingReport = filteredIncoming,
            FilteredMyListingsReport = filteredListings
        };
    }

    public async Task<ReservationDetailsViewModel?> GetReservationDetailsAsync(int studentId, int reservationId)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Item)
                .ThenInclude(i => i!.Owner)
            .Include(r => r.Requester)
            .FirstOrDefaultAsync(r => r.Id == reservationId);

        if (reservation == null || reservation.Item == null)
            return null;

        bool isRequester = reservation.RequesterId == studentId;
        bool isSeller = !reservation.Item.IsInstitutionalStoreItem && reservation.Item.OwnerId == studentId;

        if (!isRequester && !isSeller)
            return null;

        var messages = await _context.Messages
            .Include(m => m.Sender)
            .Where(m => m.ReservationId == reservationId)
            .OrderBy(m => m.SentAt)
            .ToListAsync();

        var unreadMessages = messages
            .Where(m => m.SenderId != studentId && !m.IsRead)
            .ToList();

        if (unreadMessages.Any())
        {
            foreach (var msg in unreadMessages)
            {
                msg.IsRead = true;
            }
            await _context.SaveChangesAsync();
        }

        return new ReservationDetailsViewModel
        {
            Reservation = reservation,
            Messages = messages,
            CurrentUserId = studentId,
            IsRequester = isRequester,
            IsSeller = isSeller
        };
    }

    public async Task<(bool Success, string Message)> ConfirmReservationAsync(int sellerId, int reservationId)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Item)
            .FirstOrDefaultAsync(r => r.Id == reservationId);

        if (reservation?.Item == null || reservation.Item.IsInstitutionalStoreItem || reservation.Item.OwnerId != sellerId)
            return (false, "Reservation not found or access denied.");

        if (reservation.Status != ReservationStatus.Pending)
            return (false, $"Only pending reservations can be confirmed (current: {reservation.Status}).");

        if (reservation.Item.Quantity < reservation.QuantityReserved)
            return (false, $"Insufficient stock to confirm (Available: {reservation.Item.Quantity}).");

        reservation.Status = ReservationStatus.Confirmed;
        await _context.SaveChangesAsync();

        return (true, $"Confirmed reservation stub #{reservation.ClaimStubCode}. Coordinate pickup with the buyer.");
    }

    public async Task<(bool Success, string Message)> DeclineReservationAsync(int sellerId, int reservationId)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Item)
            .FirstOrDefaultAsync(r => r.Id == reservationId);

        if (reservation?.Item == null || reservation.Item.IsInstitutionalStoreItem || reservation.Item.OwnerId != sellerId)
            return (false, "Reservation not found or access denied.");

        if (reservation.Status == ReservationStatus.Completed)
            return (false, "Completed transactions cannot be declined.");

        if (reservation.Status == ReservationStatus.Cancelled || reservation.Status == ReservationStatus.Declined)
            return (false, $"Reservation #{reservation.ClaimStubCode} is already {reservation.Status.ToString().ToLowerInvariant()}.");

        reservation.Status = ReservationStatus.Declined;
        await _context.SaveChangesAsync();

        return (true, $"Declined reservation request #{reservation.ClaimStubCode}.");
    }

    public async Task<(bool Success, string Message)> CompleteReservationAsync(int sellerId, int reservationId)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Item)
            .FirstOrDefaultAsync(r => r.Id == reservationId);

        if (reservation?.Item == null || reservation.Item.IsInstitutionalStoreItem || reservation.Item.OwnerId != sellerId)
            return (false, "Reservation not found or access denied.");

        if (reservation.Status == ReservationStatus.Completed)
            return (false, $"Stub #{reservation.ClaimStubCode} is already marked as completed.");

        if (reservation.Status == ReservationStatus.Cancelled || reservation.Status == ReservationStatus.Declined)
            return (false, $"Stub #{reservation.ClaimStubCode} was {reservation.Status.ToString().ToLowerInvariant()} and cannot be completed.");

        if (reservation.Item.Quantity < reservation.QuantityReserved)
            return (false, $"Insufficient stock on listing (Available: {reservation.Item.Quantity}, Reserved: {reservation.QuantityReserved}).");

        reservation.Item.Quantity -= reservation.QuantityReserved;
        if (reservation.Item.Quantity == 0)
        {
            reservation.Item.IsAvailable = false;
        }

        reservation.Status = ReservationStatus.Completed;
        reservation.ClaimedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return (true, $"Marked handover for stub #{reservation.ClaimStubCode} as completed!");
    }

    public async Task<(bool Success, string Message)> CancelReservationAsync(int requesterId, int reservationId)
    {
        var reservation = await _context.Reservations
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.RequesterId == requesterId);

        if (reservation == null)
            return (false, "Reservation not found.");

        if (reservation.Status == ReservationStatus.Completed)
            return (false, "Completed reservations cannot be cancelled.");

        if (reservation.Status == ReservationStatus.Cancelled || reservation.Status == ReservationStatus.Declined)
            return (false, $"Reservation #{reservation.ClaimStubCode} is already {reservation.Status.ToString().ToLowerInvariant()}.");

        reservation.Status = ReservationStatus.Cancelled;
        await _context.SaveChangesAsync();

        return (true, $"Cancelled your reservation #{reservation.ClaimStubCode}.");
    }

    public async Task<(bool Success, string Message)> SendMessageAsync(int senderId, int reservationId, string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return (false, "Message cannot be empty.");

        var reservation = await _context.Reservations
            .Include(r => r.Item)
            .FirstOrDefaultAsync(r => r.Id == reservationId);

        if (reservation?.Item == null)
            return (false, "Reservation thread not found.");

        bool isParticipant = reservation.RequesterId == senderId ||
                             (!reservation.Item.IsInstitutionalStoreItem && reservation.Item.OwnerId == senderId);

        if (!isParticipant)
            return (false, "You are not authorized to message on this reservation.");

        var trimmed = content.Trim();
        if (trimmed.Length > 1000)
            trimmed = trimmed[..1000];

        _context.Messages.Add(new Message
        {
            ReservationId = reservationId,
            SenderId = senderId,
            Content = trimmed,
            SentAt = DateTime.UtcNow,
            IsRead = false
        });

        await _context.SaveChangesAsync();
        return (true, "Message sent.");
    }

    public async Task<(string FileName, string ContentType, byte[] Content)> ExportStudentReportAsync(
        int studentId,
        string reportDataset,
        string format,
        TransactionType? transactionType,
        ReservationStatus? status,
        DateTime? startDate,
        DateTime? endDate)
    {
        var student = await _context.Users.FindAsync(studentId);
        string studentName = student?.FullName ?? "DWCC Student";
        string studentEmail = student?.DwccEmail ?? "";

        string dataset = reportDataset?.ToLowerInvariant() switch
        {
            "incoming" => "incoming",
            "listings" => "listings",
            _ => "outgoing"
        };
        bool isPdf = string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase);
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmm");

        if (dataset == "listings")
        {
            var myListings = await _context.AcademicItems
                .Where(i => i.OwnerId == studentId && !i.IsInstitutionalStoreItem)
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();

            var filtered = FilterStudentListings(myListings, transactionType, startDate, endDate);

            if (isPdf)
                return ($"Unimart_MyListings_{timestamp}.pdf", "application/pdf", BuildStudentListingsPdf(filtered, studentName, studentEmail, transactionType, startDate, endDate));

            return ($"Unimart_MyListings_{timestamp}.csv", "text/csv; charset=utf-8", BuildStudentListingsCsv(filtered, studentName, studentEmail, transactionType, startDate, endDate));
        }

        if (dataset == "incoming")
        {
            var incoming = await _context.Reservations
                .Include(r => r.Item)
                .Include(r => r.Requester)
                .Where(r => r.Item != null && r.Item.OwnerId == studentId && !r.Item.IsInstitutionalStoreItem)
                .OrderByDescending(r => r.ReservedAt)
                .ToListAsync();

            var filtered = FilterReservations(incoming, transactionType, status, startDate, endDate);

            if (isPdf)
                return ($"Unimart_IncomingHandovers_{timestamp}.pdf", "application/pdf", BuildStudentReservationsPdf(filtered, true, studentName, studentEmail, transactionType, status, startDate, endDate));

            return ($"Unimart_IncomingHandovers_{timestamp}.csv", "text/csv; charset=utf-8", BuildStudentReservationsCsv(filtered, true, studentName, studentEmail, transactionType, status, startDate, endDate));
        }

        var outgoing = await _context.Reservations
            .Include(r => r.Item)
                .ThenInclude(i => i!.Owner)
            .Where(r => r.RequesterId == studentId)
            .OrderByDescending(r => r.ReservedAt)
            .ToListAsync();

        var filteredOutgoing = FilterReservations(outgoing, transactionType, status, startDate, endDate);

        if (isPdf)
            return ($"Unimart_MyClaimStubs_{timestamp}.pdf", "application/pdf", BuildStudentReservationsPdf(filteredOutgoing, false, studentName, studentEmail, transactionType, status, startDate, endDate));

        return ($"Unimart_MyClaimStubs_{timestamp}.csv", "text/csv; charset=utf-8", BuildStudentReservationsCsv(filteredOutgoing, false, studentName, studentEmail, transactionType, status, startDate, endDate));
    }

    // =========================================================================
    // REPORT FILTER HELPERS
    // =========================================================================
    private static List<Reservation> FilterReservations(
        IEnumerable<Reservation> list,
        TransactionType? transactionType,
        ReservationStatus? status,
        DateTime? startDate,
        DateTime? endDate)
    {
        var query = list;
        if (transactionType.HasValue)
            query = query.Where(r => r.Item != null && r.Item.TransactionType == transactionType.Value);
        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);
        if (startDate.HasValue)
            query = query.Where(r => r.ReservedAt.Date >= startDate.Value.Date);
        if (endDate.HasValue)
            query = query.Where(r => r.ReservedAt.Date <= endDate.Value.Date);

        return query.OrderByDescending(r => r.ReservedAt).ToList();
    }

    private static List<AcademicItem> FilterStudentListings(
        IEnumerable<AcademicItem> items,
        TransactionType? transactionType,
        DateTime? startDate,
        DateTime? endDate)
    {
        var query = items;
        if (transactionType.HasValue)
            query = query.Where(i => i.TransactionType == transactionType.Value);
        if (startDate.HasValue)
            query = query.Where(i => i.CreatedAt.Date >= startDate.Value.Date);
        if (endDate.HasValue)
            query = query.Where(i => i.CreatedAt.Date <= endDate.Value.Date);

        return query.OrderByDescending(i => i.CreatedAt).ToList();
    }

    // =========================================================================
    // MINIMALIST CSV BUILDERS
    // =========================================================================
    private static byte[] BuildStudentReservationsCsv(
        List<Reservation> reservations,
        bool isIncoming,
        string studentName,
        string studentEmail,
        TransactionType? transactionType,
        ReservationStatus? status,
        DateTime? startDate,
        DateTime? endDate)
    {
        var sb = new StringBuilder();
        string title = isIncoming
            ? "Student Seller Activity — Incoming Requests & Handovers"
            : "Student Reservation & Claim Stub Statement";
        string modeLabel = transactionType.HasValue ? transactionType.Value.ToString() : "All Modes";
        string statusLabel = status.HasValue ? status.Value.ToString() : "All Statuses";
        string scope = $"{modeLabel}  |  {statusLabel}  |  {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} — {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

        sb.AppendLine("\"UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.\"");
        sb.AppendLine($"\"{title}\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine($"\"Student\",\"{Escape(studentName)} ({Escape(studentEmail)})\"");
        sb.AppendLine($"\"Scope\",\"{Escape(scope)}\"");
        sb.AppendLine($"\"Generated\",\"{DateTime.Now:MMM dd, yyyy · hh:mm tt}\"");
        sb.AppendLine();

        sb.AppendLine($"Claim Stub,Item Title,Subject Code,Type,{(isIncoming ? "Requester" : "Seller / Store")},Qty,Unit Price (PHP),Total (PHP),Status,Reserved Date");

        int totalQty = 0;
        decimal grandTotal = 0m;

        foreach (var r in reservations)
        {
            decimal unitPrice = r.Item?.TransactionType == TransactionType.Donation ? 0m : (r.Item?.Price ?? 0m);
            decimal lineTotal = unitPrice * r.QuantityReserved;
            totalQty += r.QuantityReserved;
            grandTotal += lineTotal;

            string party = isIncoming
                ? (r.Requester?.FullName ?? "Student")
                : (r.Item?.IsInstitutionalStoreItem == true ? "DWCC Bookstore" : (r.Item?.Owner?.FullName ?? "Student Seller"));

            sb.AppendLine(
                $"\"#{Escape(r.ClaimStubCode)}\"," +
                $"\"{Escape(r.Item?.Title ?? "Item")}\"," +
                $"\"{Escape(r.Item?.SubjectCode ?? "")}\"," +
                $"\"{r.Item?.TransactionType.ToString() ?? ""}\"," +
                $"\"{Escape(party)}\"," +
                $"{r.QuantityReserved}," +
                $"{unitPrice:F2}," +
                $"{lineTotal:F2}," +
                $"\"{r.Status}\"," +
                $"\"{r.ReservedAt:MMM dd, yyyy}\"");
        }

        sb.AppendLine();
        sb.AppendLine($"\"TOTAL\",\"{reservations.Count} Claim Stubs\",\"\",\"\",\"\",{totalQty},\"\",{grandTotal:F2},\"\",\"\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine("\"Unimart DWCC Student Campus Marketplace Portal\"");

        return ToUtf8CsvBytes(sb.ToString());
    }

    private static byte[] BuildStudentListingsCsv(
        List<AcademicItem> items,
        string studentName,
        string studentEmail,
        TransactionType? transactionType,
        DateTime? startDate,
        DateTime? endDate)
    {
        var sb = new StringBuilder();
        string modeLabel = transactionType.HasValue ? transactionType.Value.ToString() : "All Modes";
        string scope = $"{modeLabel}  |  {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} — {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

        sb.AppendLine("\"UNIMART · DIVINE WORD COLLEGE OF CALAPAN, INC.\"");
        sb.AppendLine("\"Student Marketplace — My Posted Academic Listings Report\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine($"\"Student\",\"{Escape(studentName)} ({Escape(studentEmail)})\"");
        sb.AppendLine($"\"Scope\",\"{Escape(scope)}\"");
        sb.AppendLine($"\"Generated\",\"{DateTime.Now:MMM dd, yyyy · hh:mm tt}\"");
        sb.AppendLine();

        sb.AppendLine("Item ID,Title,Subject Code,Department,Type,Condition,Price (PHP),Qty,Status,Posted Date");

        foreach (var i in items)
        {
            sb.AppendLine(
                $"{i.Id}," +
                $"\"{Escape(i.Title)}\"," +
                $"\"{Escape(i.SubjectCode)}\"," +
                $"\"{Escape(i.Department)}\"," +
                $"{i.TransactionType}," +
                $"{i.Condition}," +
                $"{i.Price:F2}," +
                $"{i.Quantity}," +
                $"\"{(i.IsAvailable ? "Active" : "Closed")}\"," +
                $"\"{i.CreatedAt:MMM dd, yyyy}\"");
        }

        sb.AppendLine();
        sb.AppendLine($"\"TOTAL\",\"{items.Count} Posted Items\",\"\",\"\",\"\",\"\",{items.Sum(x => x.Price):F2},{items.Sum(x => x.Quantity)},\"\",\"\"");
        sb.AppendLine("\"────────────────────────────────────────────────────────────\"");
        sb.AppendLine("\"Unimart DWCC Student Campus Marketplace Portal\"");

        return ToUtf8CsvBytes(sb.ToString());
    }

    // =========================================================================
    // QUESTPDF BUILDERS (#2F6B3F DWCC Branding)
    // =========================================================================
    private static byte[] BuildStudentReservationsPdf(
        List<Reservation> reservations,
        bool isIncoming,
        string studentName,
        string studentEmail,
        TransactionType? transactionType,
        ReservationStatus? status,
        DateTime? startDate,
        DateTime? endDate)
    {
        string reportTitle = isIncoming
            ? "Student Seller Activity — Incoming Requests & Handovers"
            : "Student Reservation & Claim Stub Statement";
        string metaLine = $"Student: {studentName} ({studentEmail})  |  Mode: {(transactionType.HasValue ? transactionType.Value.ToString() : "All")}  |  Status: {(status.HasValue ? status.Value.ToString() : "All")}  |  Range: {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} to {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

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
                            left.Item().Text(reportTitle).FontSize(14).Bold().FontColor("#FFFFFF");
                        });
                        row.ConstantItem(150).AlignRight().AlignMiddle().Text($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}").FontSize(8).FontColor("#FFFFFF");
                    });
                    col.Item().PaddingTop(8).PaddingBottom(6).Text(metaLine).FontSize(8.5f).FontColor("#52606D");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(72);
                        columns.RelativeColumn(2.4f);
                        columns.ConstantColumn(65);
                        columns.RelativeColumn(1.8f);
                        columns.ConstantColumn(40);
                        columns.ConstantColumn(75);
                        columns.ConstantColumn(75);
                    });

                    table.Header(header =>
                    {
                        foreach (var h in new[] { "Stub", "Item", "Type", isIncoming ? "Requester" : "Seller / Store", "Qty", "Total", "Status" })
                            header.Cell().Background("#EBF4EE").BorderBottom(1).BorderColor("#2F6B3F").Padding(6).Text(h).Bold().FontColor("#1F4B2C");
                    });

                    int totalQty = 0;
                    decimal grandTotal = 0m;

                    foreach (var r in reservations)
                    {
                        decimal unitPrice = r.Item?.TransactionType == TransactionType.Donation ? 0m : (r.Item?.Price ?? 0m);
                        decimal lineTotal = unitPrice * r.QuantityReserved;
                        totalQty += r.QuantityReserved;
                        grandTotal += lineTotal;

                        string party = isIncoming
                            ? (r.Requester?.FullName ?? "Student")
                            : (r.Item?.IsInstitutionalStoreItem == true ? "DWCC Bookstore" : (r.Item?.Owner?.FullName ?? "Student Seller"));

                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text($"#{r.ClaimStubCode}").Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text($"{r.Item?.Title ?? "Item"} ({r.Item?.SubjectCode})");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(r.Item?.TransactionType.ToString() ?? "");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(party);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text(r.QuantityReserved.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text(r.Item?.TransactionType == TransactionType.Donation ? "FREE" : $"PHP {lineTotal:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(r.Status.ToString());
                    }

                    table.Cell().ColumnSpan(4).Background("#F6F9F7").Padding(6).Text($"TOTAL ({reservations.Count} Claim Stubs)").Bold().FontColor("#2F6B3F");
                    table.Cell().Background("#F6F9F7").Padding(6).AlignRight().Text(totalQty.ToString()).Bold();
                    table.Cell().Background("#F6F9F7").Padding(6).AlignRight().Text($"PHP {grandTotal:N2}").Bold().FontColor("#2F6B3F");
                    table.Cell().Background("#F6F9F7").Padding(6).Text("");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Unimart DWCC Student Portal · Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static byte[] BuildStudentListingsPdf(
        List<AcademicItem> items,
        string studentName,
        string studentEmail,
        TransactionType? transactionType,
        DateTime? startDate,
        DateTime? endDate)
    {
        string metaLine = $"Student: {studentName} ({studentEmail})  |  Mode: {(transactionType.HasValue ? transactionType.Value.ToString() : "All")}  |  Posted Range: {(startDate.HasValue ? startDate.Value.ToString("MMM dd, yyyy") : "Beginning")} to {(endDate.HasValue ? endDate.Value.ToString("MMM dd, yyyy") : "Present")}";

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
                            left.Item().Text("Student Marketplace — My Posted Academic Listings Report").FontSize(14).Bold().FontColor("#FFFFFF");
                        });
                        row.ConstantItem(150).AlignRight().AlignMiddle().Text($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}").FontSize(8).FontColor("#FFFFFF");
                    });
                    col.Item().PaddingTop(8).PaddingBottom(6).Text(metaLine).FontSize(8.5f).FontColor("#52606D");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(65);
                        columns.RelativeColumn(2.5f);
                        columns.RelativeColumn(2f);
                        columns.ConstantColumn(65);
                        columns.ConstantColumn(75);
                        columns.ConstantColumn(45);
                        columns.ConstantColumn(65);
                    });

                    table.Header(header =>
                    {
                        foreach (var h in new[] { "Tag", "Title", "School / Dept", "Type", "Price", "Qty", "Status" })
                            header.Cell().Background("#EBF4EE").BorderBottom(1).BorderColor("#2F6B3F").Padding(6).Text(h).Bold().FontColor("#1F4B2C");
                    });

                    foreach (var i in items)
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.SubjectCode).Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.Title);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.Department);
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.TransactionType.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text(i.TransactionType == TransactionType.Donation ? "FREE" : $"PHP {i.Price:N2}");
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).AlignRight().Text(i.Quantity.ToString());
                        table.Cell().BorderBottom(0.5f).BorderColor("#DCE5DF").Padding(5).Text(i.IsAvailable ? "Active" : "Closed");
                    }

                    table.Cell().ColumnSpan(7).Background("#F6F9F7").Padding(6).Text($"TOTAL: {items.Count} posted student listings").Bold().FontColor("#2F6B3F");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Unimart DWCC Student Portal · Page ");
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