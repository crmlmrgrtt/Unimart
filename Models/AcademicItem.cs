using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Unimart.Models.Enums;

namespace Unimart.Models;

public class AcademicItem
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

    public TransactionType TransactionType { get; set; }

    public ItemCondition Condition { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }

    public int Quantity { get; set; } = 1;

    public bool IsInstitutionalStoreItem { get; set; } = false;

    public bool IsAvailable { get; set; } = true;

    public int OwnerId { get; set; }
    public User? Owner { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Domain behavior: apply business rules based on transaction type
    public decimal GetEffectiveAmount() =>
        TransactionType == TransactionType.Donation ? 0m : Price;
}