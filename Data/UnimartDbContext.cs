using Microsoft.EntityFrameworkCore;
using Unimart.Models;

namespace Unimart.Data;

public class UnimartDbContext : DbContext
{
    public UnimartDbContext(DbContextOptions<UnimartDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<AcademicItem> AcademicItems => Set<AcademicItem>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<AcademicCategory> AcademicCategories => Set<AcademicCategory>();
    public DbSet<ListingReport> ListingReports => Set<ListingReport>();
    public DbSet<SystemAuditLog> SystemAuditLogs => Set<SystemAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.DwccEmail)
            .IsUnique();

        modelBuilder.Entity<Reservation>()
            .HasIndex(r => r.ClaimStubCode)
            .IsUnique();

        modelBuilder.Entity<AcademicCategory>()
            .HasIndex(c => new { c.Department, c.SubjectCode })
            .IsUnique();
    }
}