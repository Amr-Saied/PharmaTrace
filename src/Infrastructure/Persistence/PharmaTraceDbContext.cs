using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Catalog;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Infrastructure.Persistence;

public sealed class PharmaTraceDbContext(
    DbContextOptions<PharmaTraceDbContext> options, ICurrentUser currentUser) : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Batch> Batches => Set<Batch>();

    public DbSet<Box> Boxes => Set<Box>();

    // EF Core reads these two again for every query.
    private bool SeesAllCompanies => currentUser.IsAdmin;

    // An empty Guid matches no row, so a request with no company sees nothing.
    private Guid OwnCompanyId => currentUser.CompanyId ?? Guid.Empty;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PharmaTraceDbContext).Assembly);

        // The wall between companies. EF Core adds it to every query, so a developer cannot
        // forget it. Every new table that belongs to a company needs a filter here.
        modelBuilder.Entity<Company>()
            .HasQueryFilter(company => SeesAllCompanies || company.Id == OwnCompanyId);
        modelBuilder.Entity<Location>()
            .HasQueryFilter(location => SeesAllCompanies || location.CompanyId == OwnCompanyId);
        modelBuilder.Entity<User>()
            .HasQueryFilter(user => SeesAllCompanies || user.CompanyId == OwnCompanyId);
        modelBuilder.Entity<Product>()
            .HasQueryFilter(product => SeesAllCompanies || product.ManufacturerId == OwnCompanyId);
        modelBuilder.Entity<Batch>()
            .HasQueryFilter(batch => SeesAllCompanies || batch.Product!.ManufacturerId == OwnCompanyId);

        modelBuilder.Entity<Box>()
            .HasQueryFilter(box => SeesAllCompanies || Products.Any(product =>
                product.Id == box.ProductId && product.ManufacturerId == OwnCompanyId));

        // Foreign keys between two modules are here, so no module needs the classes of another one.
        modelBuilder.Entity<Product>()
            .HasOne<Company>().WithMany().HasForeignKey(product => product.ManufacturerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Both columns together, so a box can never have a batch of another product.
        modelBuilder.Entity<Box>()
            .HasOne<Batch>().WithMany()
            .HasForeignKey(box => new { box.BatchId, box.ProductId })
            .HasPrincipalKey(batch => new { batch.Id, batch.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
