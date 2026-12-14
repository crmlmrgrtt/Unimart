using System.ComponentModel.DataAnnotations;

namespace Unimart.Models.ViewModels;

public class RegisterViewModel
{
    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    [Display(Name = "DWCC Email")]
    public string DwccEmail { get; set; } = string.Empty;

    [Required, MinLength(6), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare("Password"), DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginViewModel
{
    [Required, EmailAddress]
    [Display(Name = "DWCC Email")]
    public string DwccEmail { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

public class VerifyOtpViewModel
{
    [Required, EmailAddress]
    public string DwccEmail { get; set; } = string.Empty;

    [Required, StringLength(6, MinimumLength = 6, ErrorMessage = "Enter the 6-digit OTP sent to your email.")]
    [Display(Name = "6-Digit OTP")]
    public string OtpCode { get; set; } = string.Empty;
}