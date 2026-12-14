using Unimart.Models;
using Unimart.Models.Enums;

namespace Unimart.Services;

public interface IAuthService
{
    Task<(bool Success, string ErrorMessage)> RegisterAsync(string fullName, string dwccEmail, string password, UserRole role = UserRole.Student);
    Task<(bool Success, string ErrorMessage)> VerifyOtpAsync(string dwccEmail, string otpCode);
    Task<(bool Success, string ErrorMessage)> ResendOtpAsync(string dwccEmail);
    Task<(User? User, string ErrorMessage)> AuthenticateAsync(string dwccEmail, string password);
}