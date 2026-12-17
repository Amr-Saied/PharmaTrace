using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Infrastructure.Serialization;

internal sealed class BoxConfiguration : IEntityTypeConfiguration<Box>
{
    public void Configure(EntityTypeBuilder<Box> builder)
    {
        builder.Property(box => box.Serial).HasMaxLength(SerialNumber.Length).IsUnicode(false).IsFixedLength();
        builder.Property(box => box.Status).HasConversion<string>().HasMaxLength(32).IsUnicode(false);

        // The most important rule of the project: no serial is used twice for one product.
        builder.HasIndex(box => new { box.ProductId, box.Serial }).IsUnique();
    }
}
