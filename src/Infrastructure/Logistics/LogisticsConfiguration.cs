using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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

        // A scan and "Send" at the same moment: only one of them can change the shipment.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        builder.HasIndex(shipment => shipment.Number).IsUnique();
        builder.HasIndex(shipment => new { shipment.FromCompanyId, shipment.Status });
        builder.HasIndex(shipment => new { shipment.ToCompanyId, shipment.Status });

        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Shipments_OtherLocation", "[FromLocationId] <> [ToLocationId]");
            table.HasCheckConstraint("CK_Shipments_Counts", "[PalletCount] >= 0 AND [CartonCount] >= 0");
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
