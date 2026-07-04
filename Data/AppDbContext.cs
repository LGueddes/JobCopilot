using JobCopilot.Models;
using Microsoft.EntityFrameworkCore;

namespace JobCopilot.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<JobListing> Jobs => Set<JobListing>();
    public DbSet<JobApplication> Applications => Set<JobApplication>();
    public DbSet<CandidateProfile> Profiles => Set<CandidateProfile>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<JobListing>().HasKey(j => j.Id);
        b.Entity<JobListing>().Ignore(j => j.ShortDescription);
    }
}
