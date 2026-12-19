using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Logistics;

namespace PharmaTrace.Infrastructure.Logistics;

internal sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public const string NumberSequence = "ShipmentNumbers";

    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.Property(shipment => shipment.Id).ValueGeneratedNever();
        builder.Property(shipment => shipment.Status).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
        builder.Ignore(shipment => shipment.CanShip);
        builder.Ignore(shipment => shipment.IsComplete);
        builder.Ignore(shipment => shipment.CanArrive);
        builder.Ignore(shipment => shipment.CanReceive);

        // A scan and "Send" at the same moment: only one of them can change the shipment.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        builder.HasIndex(shipment => shipment.Number).IsUnique();
        builder.HasIndex(shipment => new { shipment.FromCompanyId, shipment.Status });
        builder.HasIndex(shipment => new { shipment.ToCompanyId, shipment.Status });

        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Shipments_OtherLocation", "[FromLocationId] <> [ToLocationId]");
            table.HasCheckConstraint("CK_Shipments_Counts", "[PalletCount] >= 0 AND [CartonCount] >= 0");
            table.HasCheckConstraint("CK_Shipments_Arrived",
                "[ArrivedPalletCount] BETWEEN 0 AND [PalletCount] AND [ArrivedCartonCount] BETWEEN 0 AND [CartonCount]");
        });
    }
}

internal sealed class ShipmentUnitConfiguration : IEntityTypeConfiguration<ShipmentUnit>
{
    public void Configure(EntityTypeBuilder<ShipmentUnit> builder)
    {
        builder.HasKey(unit => new { unit.ShipmentId, unit.UnitId });
        builder.HasOne<Shipment>().WithMany().HasForeignKey(unit => unit.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // The same pallet can travel again later, but never on two trucks at once.
        builder.HasIndex(unit => unit.UnitId).IsUnique().HasFilter("[IsActive] = 1");
    }
}

internal sealed class ShipmentExtraConfiguration : IEntityTypeConfiguration<ShipmentExtra>
{
    public void Configure(EntityTypeBuilder<ShipmentExtra> builder)
    {
        // The same wrong unit scanned twice is one line in the report.
        builder.HasKey(extra => new { extra.ShipmentId, extra.Sscc });
        builder.Property(extra => extra.Sscc).HasMaxLength(Sscc.Length).IsUnicode(false).IsFixedLength();
        builder.HasOne<Shipment>().WithMany().HasForeignKey(extra => extra.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class NoticeConfiguration : IEntityTypeConfiguration<Notice>
{
    public void Configure(EntityTypeBuilder<Notice> builder)
    {
        builder.Property(notice => notice.Id).ValueGeneratedNever();
        builder.Property(notice => notice.Type).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
        builder.HasOne<Shipment>().WithMany().HasForeignKey(notice => notice.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(notice => new { notice.CompanyId, notice.HappenedAt });
    }
}
