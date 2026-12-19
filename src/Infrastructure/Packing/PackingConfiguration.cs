using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Packing;

namespace PharmaTrace.Infrastructure.Packing;

internal sealed class LogisticUnitConfiguration : IEntityTypeConfiguration<LogisticUnit>
{
    public const string SsccSequence = "SsccNumbers";

    public void Configure(EntityTypeBuilder<LogisticUnit> builder)
    {
        builder.Property(unit => unit.Id).ValueGeneratedNever();
        builder.Property(unit => unit.Sscc).HasMaxLength(Sscc.Length).IsUnicode(false).IsFixedLength();
        builder.Property(unit => unit.Type).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
        builder.Property(unit => unit.Status).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
        builder.Ignore(unit => unit.IsReady);
        builder.Ignore(unit => unit.IsFull);
        builder.Ignore(unit => unit.CanClose);
        builder.Ignore(unit => unit.CanGoOnShipment);

        // Two scans into the same carton at the same moment: only one can change the count.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        // An SSCC is never used twice, not even after a carton is opened again.
        builder.HasIndex(unit => unit.Sscc).IsUnique();
        builder.HasIndex(unit => new { unit.CompanyId, unit.Status });

        // Two pallets that take the same carton at the same moment: the row version of the carton stops one.
        builder.HasOne<LogisticUnit>().WithMany().HasForeignKey(unit => unit.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_LogisticUnits_BoxCount", "[BoxCount] >= 0 AND [BoxCount] <= ISNULL([Capacity], 0)");
            table.HasCheckConstraint(
                "CK_LogisticUnits_PalletOutside", "[Type] <> 'Pallet' OR [ParentId] IS NULL");
            table.HasCheckConstraint(
                "CK_LogisticUnits_CartonCount", "[CartonCount] >= 0 AND ([Type] = 'Pallet' OR [CartonCount] = 0)");
        });
    }
}
