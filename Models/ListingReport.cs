using System.ComponentModel.DataAnnotations;

namespace Unimart.Models;

public class ListingReport
{
    public int Id { get; set; }

    public int ItemId { get; set; }
    public AcademicItem? Item { get; set; }

    public int ReporterId { get; set; }
    public User? Reporter { get; set; }

    [Required, StringLength(100)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(500)]
    public string Details { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string Status { get; set; } = "Pending"; // Pending, Resolved, Dismissed

    [StringLength(500)]
    public string? AdminNotes { get; set; }

    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAt { get; set; }
}