using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Unimart.Data;
using Unimart.Models;
using Unimart.Models.Enums;

namespace Unimart.Services;

public class AuthService : IAuthService
{
    private readonly UnimartDbContext _context;
    private readonly IEmailService _emailService;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public AuthService(UnimartDbContext context, IEmailService emailService)
    {
        _context = context;
        _emailService = emailService;
    }

    private static string GenerateOtp() =>
        RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

    public async Task<(bool Success, string ErrorMessage)> RegisterAsync(
        string fullName, string dwccEmail, string password, UserRole role = UserRole.Student)
    {
        var normalizedEmail = dwccEmail.Trim().ToLower();
        var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.DwccEmail == normalizedEmail);

        if (existingUser is not null && existingUser.IsEmailVerified)
            return (false, "An account with this DWCC email already exists.");

        var otp = GenerateOtp();

        if (existingUser is not null && !existingUser.IsEmailVerified)
        {
            existingUser.FullName = fullName.Trim();
            existingUser.PasswordHash = _passwordHasher.HashPassword(existingUser, password);
            existingUser.OtpCode = otp;
            existingUser.OtpExpiry = DateTime.UtcNow.AddMinutes(10);
            await _context.SaveChangesAsync();
            await _emailService.SendOtpEmailAsync(existingUser.DwccEmail, existingUser.FullName, otp);
            return (true, string.Empty);
        }

        var user = new User
        {
            FullName = fullName.Trim(),
            DwccEmail = normalizedEmail,
            Role = role,
            IsEmailVerified = false,
            OtpCode = otp,
            OtpExpiry = DateTime.UtcNow.AddMinutes(10)
        };

        if (!user.HasValidDwccDomain())
            return (false, "Please use an official @dwcc.edu.ph institutional email address.");

        user.PasswordHash = _passwordHasher.HashPassword(user, password);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        await _emailService.SendOtpEmailAsync(user.DwccEmail, user.FullName, otp);

        return (true, string.Empty);
    }

    public async Task<(bool Success, string ErrorMessage)> VerifyOtpAsync(string dwccEmail, string otpCode)
    {
        var normalizedEmail = dwccEmail.Trim().ToLower();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.DwccEmail == normalizedEmail);

        if (user is null)
            return (false, "Account not found.");

        if (user.IsEmailVerified)
            return (true, string.Empty);

        if (!user.IsOtpValid(otpCode))
            return (false, "Invalid or expired OTP code. Please try again or request a new code.");

        user.IsEmailVerified = true;
        user.OtpCode = null;
        user.OtpExpiry = null;
        await _context.SaveChangesAsync();

        return (true, string.Empty);
    }

    public async Task<(bool Success, string ErrorMessage)> ResendOtpAsync(string dwccEmail)
    {
        var normalizedEmail = dwccEmail.Trim().ToLower();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.DwccEmail == normalizedEmail);

        if (user is null)
            return (false, "Account not found.");

        if (user.IsEmailVerified)
            return (false, "This account is already verified.");

        var otp = GenerateOtp();
        user.OtpCode = otp;
        user.OtpExpiry = DateTime.UtcNow.AddMinutes(10);
        await _context.SaveChangesAsync();

        await _emailService.SendOtpEmailAsync(user.DwccEmail, user.FullName, otp);
        return (true, string.Empty);
    }

    public async Task<(User? User, string ErrorMessage)> AuthenticateAsync(string dwccEmail, string password)
    {
        var normalizedEmail = dwccEmail.Trim().ToLower();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.DwccEmail == normalizedEmail && u.IsActive);

        if (user is null)
            return (null, "Invalid DWCC email or password.");

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result != PasswordVerificationResult.Success)
            return (null, "Invalid DWCC email or password.");

        if (!user.IsEmailVerified)
            return (null, "UNVERIFIED");

        return (user, string.Empty);
    }
}