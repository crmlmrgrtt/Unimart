using Unimart.Models;
using Unimart.Models.Enums;

namespace Unimart.Models.Student;

public class MyReservationsViewModel
{
    public string ActiveTab { get; set; } = "outgoing";
    public List<Reservation> OutgoingReservations { get; set; } = new();
    public List<Reservation> IncomingReservations { get; set; } = new();
    public Dictionary<int, int> UnreadCountsByReservation { get; set; } = new();

    // Student Report & Export Filters ("outgoing", "incoming", or "listings")
    public string ReportDataset { get; set; } = "outgoing";
    public TransactionType? ReportTransactionType { get; set; }
    public ReservationStatus? ReportStatus { get; set; }
    public DateTime? ReportStartDate { get; set; }
    public DateTime? ReportEndDate { get; set; }

    // Student Report Preview Collections
    public List<Reservation> FilteredOutgoingReport { get; set; } = new();
    public List<Reservation> FilteredIncomingReport { get; set; } = new();
    public List<AcademicItem> FilteredMyListingsReport { get; set; } = new();
}

public class ReservationDetailsViewModel
{
    public Reservation Reservation { get; set; } = null!;
    public List<Message> Messages { get; set; } = new();
    public int CurrentUserId { get; set; }
    public bool IsRequester { get; set; }
    public bool IsSeller { get; set; }
}