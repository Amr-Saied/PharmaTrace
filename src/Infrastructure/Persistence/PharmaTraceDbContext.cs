using Microsoft.EntityFrameworkCore;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Infrastructure.Persistence;

public sealed class PharmaTraceDbContext(DbContextOptions<PharmaTraceDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PharmaTraceDbContext).Assembly);
}
