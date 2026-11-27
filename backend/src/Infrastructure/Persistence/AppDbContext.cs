using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Domain.Common;
using SprintForge.Domain.Entities;

namespace SprintForge.Infrastructure.Persistence;

public class AppDbContext : DbContext, IAppDbContext
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WorkspaceMembership> WorkspaceMemberships => Set<WorkspaceMembership>();
    public DbSet<WorkspaceInvitation> WorkspaceInvitations => Set<WorkspaceInvitation>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Sprint> Sprints => Set<Sprint>();
    public DbSet<Issue> Issues => Set<Issue>();
    public DbSet<IssueComment> IssueComments => Set<IssueComment>();
    public DbSet<IssueActivity> IssueActivities => Set<IssueActivity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Multi-tenant Global Query Filters evaluated dynamically per scoped DbContext instance.
        modelBuilder.Entity<WorkspaceMembership>()
            .HasQueryFilter(e => !_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId);

        modelBuilder.Entity<WorkspaceInvitation>()
            .HasQueryFilter(e => !_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId);

        modelBuilder.Entity<Project>()
            .HasQueryFilter(e => !_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId);

        modelBuilder.Entity<Sprint>()
            .HasQueryFilter(e => !_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId);

        modelBuilder.Entity<Issue>()
            .HasQueryFilter(e => !_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId);

        modelBuilder.Entity<IssueComment>()
            .HasQueryFilter(e => !_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId);

        modelBuilder.Entity<IssueActivity>()
            .HasQueryFilter(e => !_tenantContext.HasWorkspace || e.WorkspaceId == _tenantContext.WorkspaceId);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = entry.Entity.CreatedAt == default ? now : entry.Entity.CreatedAt;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
