using FileAnalysisService.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace FileAnalysisService.Data
{
    public class AnalysisDbContext : DbContext
    {
        public DbSet<ReportEntity> Reports { get; set; }

        public AnalysisDbContext(DbContextOptions<AnalysisDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ReportEntity>(entity =>
            {
                entity.Property(e => e.MatchedFiles)
                    .HasConversion(
                        v => string.Join("|||", v ?? Array.Empty<string>()),
                        v => string.IsNullOrEmpty(v) ? Array.Empty<string>() : v.Split("|||", StringSplitOptions.RemoveEmptyEntries),
                        new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<string[]>(
                            (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
                            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
                            c => c.ToArray()))
                    .HasColumnType("text");
            });
        }
    }
}

