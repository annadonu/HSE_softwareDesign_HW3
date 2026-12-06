using AnalyzeService.Models;
using Microsoft.EntityFrameworkCore;
namespace AnalyzeService.Infrastructure;
public sealed class AnalyzeDbContext(DbContextOptions<AnalyzeDbContext> options) : DbContext(options)
{
    public DbSet<BuildReport> BuildReports => Set<BuildReport>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BuildReport>().HasKey(x => x.Id);
        modelBuilder.Entity<BuildReport>().HasIndex(x => x.SubmissionId).IsUnique();
        modelBuilder.Entity<BuildReport>().HasIndex(x => new { x.AssignmentId, x.CreatedAt });
    }
}
