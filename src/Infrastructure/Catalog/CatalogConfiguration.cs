using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Catalog;

namespace PharmaTrace.Infrastructure.Catalog;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.Property(product => product.Id).ValueGeneratedNever();
        builder.Property(product => product.Gtin).HasMaxLength(Gtin.Length).IsUnicode(false).IsFixedLength();
        builder.Property(product => product.Name).HasMaxLength(Product.MaximumNameLength);

        // Changing the GTIN and adding the first batch both change this row.
        // With the row version, they cannot both succeed at the same moment.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        builder.HasIndex(product => product.Gtin).IsUnique();

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Products_BoxesPerCarton", $"[BoxesPerCarton] BETWEEN 1 AND {Product.MaximumBoxesPerCarton}"));
    }
}

internal sealed class BatchConfiguration : IEntityTypeConfiguration<Batch>
{
    public void Configure(EntityTypeBuilder<Batch> builder)
    {
        builder.Property(batch => batch.Id).ValueGeneratedNever();
        builder.Property(batch => batch.BatchNumber).HasMaxLength(Batch.MaximumNumberLength).IsUnicode(false);
        builder.Property(batch => batch.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Ignore(batch => batch.CanChange);

        builder.HasIndex(batch => new { batch.ProductId, batch.BatchNumber }).IsUnique();
        builder.HasOne(batch => batch.Product).WithMany().HasForeignKey(batch => batch.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Batches_PlannedQuantity", $"[PlannedQuantity] BETWEEN 1 AND {Batch.MaximumQuantity}"));
    }
}
