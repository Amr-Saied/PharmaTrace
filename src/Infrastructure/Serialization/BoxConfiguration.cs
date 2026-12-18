using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Infrastructure.Serialization;

internal sealed class BoxConfiguration : IEntityTypeConfiguration<Box>
{
    public void Configure(EntityTypeBuilder<Box> builder)
    {
        builder.Property(box => box.Serial).HasMaxLength(SerialNumber.Length).IsUnicode(false).IsFixedLength();
        builder.Property(box => box.Status).HasConversion<string>().HasMaxLength(32).IsUnicode(false)
            // Two messages for one box at the same moment: only one can save.
            .IsConcurrencyToken();

        // The most important rule of the project: no serial is used twice for one product.
        builder.HasIndex(box => new { box.ProductId, box.Serial }).IsUnique();

        // For the live progress and for the next boxes of the line.
        builder.HasIndex(box => new { box.BatchId, box.Status });

        // Two cartons that take the same box at the same moment: the second save finds a changed row.
        builder.Property(box => box.CartonId).IsConcurrencyToken();
        builder.HasIndex(box => box.CartonId);
    }
}
