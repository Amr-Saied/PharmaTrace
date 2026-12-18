using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Tracing;

namespace PharmaTrace.Infrastructure.Tracing;

internal sealed class TraceEventConfiguration : IEntityTypeConfiguration<TraceEvent>
{
    // The migration creates these triggers. They refuse every UPDATE and DELETE.
    public const string EventsTrigger = "TR_TraceEvents_AppendOnly";
    public const string ItemsTrigger = "TR_TraceEventItems_AppendOnly";

    public void Configure(EntityTypeBuilder<TraceEvent> builder)
    {
        builder.Property(trace => trace.Id).ValueGeneratedNever();
        builder.Property(trace => trace.Type).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
        builder.Property(trace => trace.Reason).HasMaxLength(500);

        builder.HasMany(trace => trace.Items).WithOne().HasForeignKey(item => item.EventId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(trace => trace.Items).HasField("_items");

        builder.HasIndex(trace => trace.HappenedAt);

        // EF Core must know about the trigger. Then it saves without OUTPUT, which a trigger forbids.
        builder.ToTable(table => table.HasTrigger(EventsTrigger));
    }
}

internal sealed class TraceEventItemConfiguration : IEntityTypeConfiguration<TraceEventItem>
{
    public void Configure(EntityTypeBuilder<TraceEventItem> builder)
    {
        builder.HasIndex(item => item.BoxId);
        builder.HasIndex(item => item.UnitId);

        builder.ToTable(table =>
        {
            table.HasTrigger(TraceEventConfiguration.ItemsTrigger);
            table.HasCheckConstraint(
                "CK_TraceEventItems_BoxOrUnit", "([BoxId] IS NULL AND [UnitId] IS NOT NULL) OR ([BoxId] IS NOT NULL AND [UnitId] IS NULL)");
        });
    }
}
