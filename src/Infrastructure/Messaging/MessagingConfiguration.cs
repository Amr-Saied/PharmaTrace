using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Common;

namespace PharmaTrace.Infrastructure.Messaging;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.Property(message => message.Id).ValueGeneratedNever();
        builder.Property(message => message.Queue).HasMaxLength(100).IsUnicode(false);

        // Only the waiting messages are in this index, so it stays small.
        builder.HasIndex(message => message.CreatedAt).HasFilter("[SentAt] IS NULL");
    }
}

internal sealed class IdempotencyKeyConfiguration : IEntityTypeConfiguration<IdempotencyKey>
{
    public void Configure(EntityTypeBuilder<IdempotencyKey> builder)
    {
        builder.HasKey(done => new { done.UserId, done.Key });
        builder.Property(done => done.Target).HasMaxLength(100).IsUnicode(false);
    }
}
