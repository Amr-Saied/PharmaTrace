using Microsoft.EntityFrameworkCore;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Catalog;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Domain.Logistics;
using PharmaTrace.Domain.Packing;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Domain.Tracing;
using PharmaTrace.Infrastructure.Logistics;
using PharmaTrace.Infrastructure.Packing;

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

    public DbSet<LogisticUnit> LogisticUnits => Set<LogisticUnit>();

    public DbSet<Shipment> Shipments => Set<Shipment>();

    public DbSet<ShipmentUnit> ShipmentUnits => Set<ShipmentUnit>();

    public DbSet<ShipmentExtra> ShipmentExtras => Set<ShipmentExtra>();

    public DbSet<Notice> Notices => Set<Notice>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();

    public DbSet<TraceEvent> TraceEvents => Set<TraceEvent>();

    public DbSet<TraceEventItem> TraceEventItems => Set<TraceEventItem>();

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
        modelBuilder.Entity<LogisticUnit>()
            .HasQueryFilter(unit => SeesAllCompanies || unit.CompanyId == OwnCompanyId);

        // The sender sees all its shipments. The destination sees one only after it has left.
        modelBuilder.Entity<Shipment>()
            .HasQueryFilter(shipment => SeesAllCompanies || shipment.FromCompanyId == OwnCompanyId
                || (shipment.ToCompanyId == OwnCompanyId
                    && shipment.Status != ShipmentStatus.Draft && shipment.Status != ShipmentStatus.Cancelled));
        modelBuilder.Entity<ShipmentUnit>()
            .HasQueryFilter(unit => SeesAllCompanies || Shipments.Any(shipment => shipment.Id == unit.ShipmentId));
        modelBuilder.Entity<ShipmentExtra>()
            .HasQueryFilter(extra => SeesAllCompanies || Shipments.Any(shipment => shipment.Id == extra.ShipmentId));
        modelBuilder.Entity<Notice>()
            .HasQueryFilter(notice => SeesAllCompanies || notice.CompanyId == OwnCompanyId);

        // A company sees the events at its own locations. The journey across companies comes in milestone 7.
        modelBuilder.Entity<TraceEvent>()
            .HasQueryFilter(trace => SeesAllCompanies || Locations.Any(location =>
                location.Id == trace.LocationId && location.CompanyId == OwnCompanyId));
        modelBuilder.Entity<TraceEventItem>()
            .HasQueryFilter(item => SeesAllCompanies || TraceEvents.Any(trace => trace.Id == item.EventId));

        // Carton codes: one number for each new carton or pallet, also with two requests at once.
        modelBuilder.HasSequence<long>(LogisticUnitConfiguration.SsccSequence);
        modelBuilder.HasSequence<long>(ShipmentConfiguration.NumberSequence).StartsAt(1001);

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

        modelBuilder.Entity<Box>()
            .HasOne<LogisticUnit>().WithMany().HasForeignKey(box => box.CartonId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<LogisticUnit>(unit =>
        {
            unit.HasOne<Company>().WithMany().HasForeignKey(carton => carton.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            unit.HasOne<Location>().WithMany().HasForeignKey(carton => carton.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
            unit.HasOne<Batch>().WithMany().HasForeignKey(carton => carton.BatchId)
                .OnDelete(DeleteBehavior.Restrict);
            unit.HasOne<Shipment>().WithMany().HasForeignKey(saved => saved.ShipmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Shipment>(shipment =>
        {
            shipment.HasOne<Company>().WithMany().HasForeignKey(saved => saved.FromCompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            shipment.HasOne<Company>().WithMany().HasForeignKey(saved => saved.ToCompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            shipment.HasOne<Location>().WithMany().HasForeignKey(saved => saved.FromLocationId)
                .OnDelete(DeleteBehavior.Restrict);
            shipment.HasOne<Location>().WithMany().HasForeignKey(saved => saved.ToLocationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ShipmentUnit>()
            .HasOne<LogisticUnit>().WithMany().HasForeignKey(saved => saved.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ShipmentExtra>()
            .HasOne<User>().WithMany().HasForeignKey(saved => saved.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Notice>()
            .HasOne<Company>().WithMany().HasForeignKey(saved => saved.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<IdempotencyKey>()
            .HasOne<User>().WithMany().HasForeignKey(saved => saved.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<TraceEvent>(trace =>
        {
            trace.HasOne<Location>().WithMany().HasForeignKey(saved => saved.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
            trace.HasOne<User>().WithMany().HasForeignKey(saved => saved.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TraceEventItem>(item =>
        {
            item.HasOne<Box>().WithMany().HasForeignKey(saved => saved.BoxId).OnDelete(DeleteBehavior.Restrict);
            item.HasOne<LogisticUnit>().WithMany().HasForeignKey(saved => saved.UnitId)
                .OnDelete(DeleteBehavior.Restrict);
            item.HasOne<LogisticUnit>().WithMany().HasForeignKey(saved => saved.ParentUnitId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
