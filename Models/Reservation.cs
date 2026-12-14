using Unimart.Models.Enums;

namespace Unimart.Models;

public class Reservation
{
    public int Id { get; set; }

    public string ClaimStubCode { get; set; } = Guid.NewGuid().ToString("N")[..8].ToUpper();

    public int ItemId { get; set; }
    public AcademicItem? Item { get; set; }

    public int RequesterId { get; set; }
    public User? Requester { get; set; }

    public int QuantityReserved { get; set; } = 1;

    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;

    public DateTime ReservedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ClaimedAt { get; set; }
}