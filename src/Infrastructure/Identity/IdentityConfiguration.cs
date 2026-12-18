using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Infrastructure.Identity;

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.Property(company => company.Id).ValueGeneratedNever();
        builder.Property(company => company.Name).HasMaxLength(200);
        builder.Property(company => company.Type).HasConversion<string>().HasMaxLength(32);

        builder.HasIndex(company => company.Name).IsUnique();

        // Two factories with one prefix could make the same carton code.
        builder.Property(company => company.Gs1Prefix).HasMaxLength(10).IsUnicode(false);
        builder.HasIndex(company => company.Gs1Prefix).IsUnique().HasFilter("[Gs1Prefix] IS NOT NULL");
    }
}

internal sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.Property(location => location.Id).ValueGeneratedNever();
        builder.Property(location => location.Gln).HasMaxLength(Gln.Length).IsUnicode(false).IsFixedLength();
        builder.Property(location => location.Name).HasMaxLength(200);

        builder.HasIndex(location => location.Gln).IsUnique();
        builder.HasOne<Company>().WithMany().HasForeignKey(location => location.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(user => user.Id).ValueGeneratedNever();
        builder.Property(user => user.Email).HasMaxLength(256);
        builder.Property(user => user.PasswordHash).HasMaxLength(256);
        builder.Property(user => user.Role).HasConversion<string>().HasMaxLength(32);

        builder.HasIndex(user => user.Email).IsUnique();
        builder.HasOne(user => user.Company).WithMany().HasForeignKey(user => user.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Users_OnlyAdminHasNoCompany",
            "([Role] = 'Admin' AND [CompanyId] IS NULL) OR ([Role] <> 'Admin' AND [CompanyId] IS NOT NULL)"));
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.Property(token => token.Id).ValueGeneratedNever();
        builder.Property(token => token.TokenHash).HasMaxLength(64).IsUnicode(false).IsFixedLength();

        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(token => token.UserId);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.Action).HasMaxLength(64).IsUnicode(false);

        builder.HasIndex(entry => entry.HappenedAt);
        builder.HasOne<User>().WithMany().HasForeignKey(entry => entry.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
