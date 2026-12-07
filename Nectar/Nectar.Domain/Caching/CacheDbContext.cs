namespace Nectar.Domain.Caching;

using Microsoft.EntityFrameworkCore;

public class CacheDbContext : DbContext
{
    public DbSet<CacheEntry> CacheEntries => Set<CacheEntry>();

    public CacheDbContext(
        DbContextOptions<CacheDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CacheEntry>()
            .HasKey(entry => entry.Key);
    }
}