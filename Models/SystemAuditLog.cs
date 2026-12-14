using System.ComponentModel.DataAnnotations;

namespace Unimart.Models;

public class SystemAuditLog
{
    public int Id { get; set; }

    public int AdminUserId { get; set; }
    public User? AdminUser { get; set; }

    [Required, StringLength(100)]
    public string Action { get; set; } = string.Empty; // RoleUpdated, AccountSuspended, ListingRemoved, CategoryAdded, ReportExported

    [Required, StringLength(80)]
    public string TargetEntity { get; set; } = string.Empty; // User, AcademicItem, ListingReport, AcademicCategory, SystemReport

    public int? TargetEntityId { get; set; }

    [StringLength(500)]
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}