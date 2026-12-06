using Microsoft.EntityFrameworkCore;
using StoreService.Models;
namespace StoreService.Infrastructure;
public sealed class StoreDbContext(DbContextOptions<StoreDbContext> options) : DbContext(options)
{
    public DbSet<Artifact> Artifacts => Set<Artifact>();
    public DbSet<Submission> Submissions => Set<Submission>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Artifact>().HasKey(x => x.Id);
        modelBuilder.Entity<Submission>().HasKey(x => x.Id);
        modelBuilder.Entity<Submission>().HasIndex(x => new { x.StudentName, x.AssignmentId, x.AttemptNumber }).IsUnique();
        modelBuilder.Entity<Submission>().HasOne(x => x.Artifact).WithOne().HasForeignKey<Submission>(x => x.ArtifactId).OnDelete(DeleteBehavior.Cascade);
    }
}
