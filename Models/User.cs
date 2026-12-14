using System.ComponentModel.DataAnnotations;
using Unimart.Models.Enums;

namespace Unimart.Models;

public class User
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string DwccEmail { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Student;

    public bool IsEmailVerified { get; set; } = false;

    public bool IsActive { get; set; } = true;

    [StringLength(6)]
    public string? OtpCode { get; set; }

    public DateTime? OtpExpiry { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool HasValidDwccDomain() =>
        DwccEmail.EndsWith("@dwcc.edu.ph", StringComparison.OrdinalIgnoreCase);

    public bool IsOtpValid(string code) =>
        !string.IsNullOrWhiteSpace(OtpCode)
        && OtpExpiry.HasValue
        && DateTime.UtcNow <= OtpExpiry.Value
        && OtpCode == code.Trim();
}