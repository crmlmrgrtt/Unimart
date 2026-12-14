using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Unimart.Data;
using Unimart.Services;
using Unimart.Services.BookstoreAdmin;
using Unimart.Services.SystemAdmin;

var builder = WebApplication.CreateBuilder(args);

// Configure MVC + Role-Based Razor View Subfolders
builder.Services.AddControllersWithViews()
    .AddRazorOptions(options =>
    {
        options.ViewLocationFormats.Add("/Views/Student/{1}/{0}.cshtml");
        options.ViewLocationFormats.Add("/Views/BookstoreAdmin/{1}/{0}.cshtml");
        options.ViewLocationFormats.Add("/Views/SystemAdmin/{1}/{0}.cshtml");
    });

// Configure Laragon MySQL Database (Pomelo EF Core)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<UnimartDbContext>(options =>
    options.UseMySql(
        connectionString,
        ServerVersion.AutoDetect(connectionString),
        mySqlOptions => mySqlOptions.EnableRetryOnFailure(maxRetryCount: 3)
    )
);

// Register Services
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IListingService, ListingService>();
builder.Services.AddScoped<IReservationService, ReservationService>();

// Register Role-Specific Services
builder.Services.AddScoped<IBookstoreInventoryService, BookstoreInventoryService>();
builder.Services.AddScoped<ISystemAdminService, SystemAdminService>();

// Configure Cookie Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
    });

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
var app = builder.Build();

// Seed initial DWCC users, schools/categories, store items, and peer listings
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<UnimartDbContext>();
    await DbSeeder.SeedAsync(dbContext);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication(); // Must come before UseAuthorization
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();