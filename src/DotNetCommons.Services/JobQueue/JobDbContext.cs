using Microsoft.EntityFrameworkCore;

namespace DotNetCommons.Services.JobQueue;

public class JobDbContext : DbContext
{
    public DbSet<DbJobArchive> JobArchive { get; set; }
    public DbSet<DbJobQueue> JobQueue { get; set; }
    public DbSet<DbJobType> JobTypes { get; set; }
    public DbSet<DbJobWorker> JobWorkers { get; set; }

    /// <summary>For subclasses that configure the provider in <c>OnConfiguring</c>.</summary>
    public JobDbContext()
    {
    }

    /// <summary>For <c>AddDbContext&lt;JobDbContext&gt;(options =&gt; ...)</c>.</summary>
    public JobDbContext(DbContextOptions<JobDbContext> options) : base(options)
    {
    }

    /// <summary>For subclasses registered with their own options type.</summary>
    protected JobDbContext(DbContextOptions options) : base(options)
    {
    }
}