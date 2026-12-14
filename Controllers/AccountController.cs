using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Unimart.Models.Enums;
using Unimart.Models.ViewModels;
using Unimart.Services;

namespace Unimart.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _authService;

    public AccountController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var (success, errorMessage) = await _authService.RegisterAsync(model.FullName, model.DwccEmail, model.Password);
        if (!success)
        {
            ModelState.AddModelError(string.Empty, errorMessage);
            return View(model);
        }

        TempData["InfoMessage"] = $"We sent a 6-digit OTP to {model.DwccEmail}. Enter it below to verify your account.";
        return RedirectToAction(nameof(VerifyOtp), new { email = model.DwccEmail });
    }

    [HttpGet]
    public IActionResult VerifyOtp(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return RedirectToAction(nameof(Register));

        return View(new VerifyOtpViewModel { DwccEmail = email });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(VerifyOtpViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var (success, errorMessage) = await _authService.VerifyOtpAsync(model.DwccEmail, model.OtpCode);
        if (!success)
        {
            ModelState.AddModelError(string.Empty, errorMessage);
            return View(model);
        }

        TempData["SuccessMessage"] = "Your DWCC email has been verified! You can now sign in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendOtp(string email)
    {
        var (success, errorMessage) = await _authService.ResendOtpAsync(email);
        TempData[success ? "InfoMessage" : "ErrorMessage"] = success
            ? "A new 6-digit OTP has been sent to your email."
            : errorMessage;

        return RedirectToAction(nameof(VerifyOtp), new { email });
    }

    [HttpGet]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole(nameof(UserRole.SystemAdmin)))
                return RedirectToAction("Index", "Admin");

            if (User.IsInRole(nameof(UserRole.BookstoreAdmin)))
                return RedirectToAction("Index", "BookstoreInventory");

            return RedirectToAction("Index", "Listings");
        }

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var (user, errorMessage) = await _authService.AuthenticateAsync(model.DwccEmail, model.Password);

        if (errorMessage == "UNVERIFIED")
        {
            await _authService.ResendOtpAsync(model.DwccEmail);
            TempData["InfoMessage"] = "Your email isn't verified yet. We sent a new 6-digit OTP to your DWCC email.";
            return RedirectToAction(nameof(VerifyOtp), new { email = model.DwccEmail });
        }

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, string.IsNullOrWhiteSpace(errorMessage) ? "Invalid DWCC email or password." : errorMessage);
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.DwccEmail),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        return RedirectByRole(user.Role);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    public IActionResult AccessDenied() => View();

    private IActionResult RedirectByRole(UserRole role) => role switch
    {
        UserRole.SystemAdmin => RedirectToAction("Index", "Admin"),
        UserRole.BookstoreAdmin => RedirectToAction("Index", "BookstoreInventory"),
        _ => RedirectToAction("Index", "Listings")
    };
}