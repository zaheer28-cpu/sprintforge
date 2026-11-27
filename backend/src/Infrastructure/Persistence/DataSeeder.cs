using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Infrastructure.Persistence;

public class DataSeeder
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;

    public DataSeeder(AppDbContext db, IPasswordHasher passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await _db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTime.UtcNow;

        // Users
        var maya = new User
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
            Email = "admin@acme.dev",
            FullName = "Maya Lin",
            PasswordHash = _passwordHasher.Hash("Admin123!"),
            AvatarColor = "#6366f1"
        };
        var jordan = new User
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
            Email = "pm@acme.dev",
            FullName = "Jordan Rivera",
            PasswordHash = _passwordHasher.Hash("Manager123!"),
            AvatarColor = "#0ea5e9"
        };
        var alex = new User
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
            Email = "dev@acme.dev",
            FullName = "Alex Chen",
            PasswordHash = _passwordHasher.Hash("Dev123!"),
            AvatarColor = "#10b981"
        };
        var samira = new User
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111104"),
            Email = "globex@globex.dev",
            FullName = "Samira Patel",
            PasswordHash = _passwordHasher.Hash("Globex123!"),
            AvatarColor = "#ec4899"
        };

        _db.Users.AddRange(maya, jordan, alex, samira);

        // Workspaces (Multi-Tenancy)
        var acmeWorkspace = new Workspace
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222201"),
            Name = "Acme Engineering",
            Slug = "acme-engineering",
            Description = "Core SaaS platform and web portal engineering organization."
        };
        var sandboxWorkspace = new Workspace
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222202"),
            Name = "Acme Sandbox",
            Slug = "acme-sandbox",
            Description = "Internal R&D experiments (Maya is Developer, Alex is Admin)."
        };
        var globexWorkspace = new Workspace
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222203"),
            Name = "Globex Labs",
            Slug = "globex-labs",
            Description = "Completely isolated tenant organization for AI & ML ops."
        };

        _db.Workspaces.AddRange(acmeWorkspace, sandboxWorkspace, globexWorkspace);

        // Memberships
        _db.WorkspaceMemberships.AddRange(
            new WorkspaceMembership { WorkspaceId = acmeWorkspace.Id, UserId = maya.Id, Role = WorkspaceRole.Admin, JoinedAt = now.AddDays(-30) },
            new WorkspaceMembership { WorkspaceId = acmeWorkspace.Id, UserId = jordan.Id, Role = WorkspaceRole.ProjectManager, JoinedAt = now.AddDays(-25) },
            new WorkspaceMembership { WorkspaceId = acmeWorkspace.Id, UserId = alex.Id, Role = WorkspaceRole.Developer, JoinedAt = now.AddDays(-20) },

            // Second workspace where roles flip!
            new WorkspaceMembership { WorkspaceId = sandboxWorkspace.Id, UserId = alex.Id, Role = WorkspaceRole.Admin, JoinedAt = now.AddDays(-15) },
            new WorkspaceMembership { WorkspaceId = sandboxWorkspace.Id, UserId = maya.Id, Role = WorkspaceRole.Developer, JoinedAt = now.AddDays(-14) },

            // Isolated tenant
            new WorkspaceMembership { WorkspaceId = globexWorkspace.Id, UserId = samira.Id, Role = WorkspaceRole.Admin, JoinedAt = now.AddDays(-10) }
        );

        // Projects
        var coreProject = new Project
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333301"),
            WorkspaceId = acmeWorkspace.Id,
            Name = "Core Platform API",
            Key = "ISSUE",
            Description = "Distributed backend services, authentication, SignalR hubs, and webhooks.",
            GitHubRepository = "acme/core-platform",
            NextIssueNumber = 127
        };

        var webProject = new Project
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333302"),
            WorkspaceId = acmeWorkspace.Id,
            Name = "Customer Portal UI",
            Key = "WEB",
            Description = "React + TypeScript Kanban workspace and design system.",
            GitHubRepository = "acme/customer-portal",
            NextIssueNumber = 14
        };

        var sandboxProject = new Project
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333303"),
            WorkspaceId = sandboxWorkspace.Id,
            Name = "Prototype Lab",
            Key = "LAB",
            Description = "Rapid prototypes and internal developer tooling.",
            NextIssueNumber = 3
        };

        var globexProject = new Project
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333304"),
            WorkspaceId = globexWorkspace.Id,
            Name = "Globex ML Pipeline",
            Key = "GLX",
            Description = "Confidential multi-tenant ML feature store (isolated from Acme).",
            GitHubRepository = "globex/ml-pipeline",
            NextIssueNumber = 3
        };

        _db.Projects.AddRange(coreProject, webProject, sandboxProject, globexProject);

        // Sprints
        var acmeSprint14 = new Sprint
        {
            Id = Guid.Parse("44444444-4444-4444-4444-444444444401"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            Name = "Sprint 14: Real-Time & Auth",
            Goal = "Ship JWT refresh rotation, SignalR Kanban sync, and GitHub webhook automation.",
            Status = SprintStatus.Active,
            StartDate = now.AddDays(-5),
            EndDate = now.AddDays(9)
        };

        var acmeSprint15 = new Sprint
        {
            Id = Guid.Parse("44444444-4444-4444-4444-444444444402"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            Name = "Sprint 15: Audit & Scale",
            Goal = "Rate limiting, distributed Redis locks, and billing webhooks.",
            Status = SprintStatus.Planned,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(24)
        };

        var webSprint8 = new Sprint
        {
            Id = Guid.Parse("44444444-4444-4444-4444-444444444403"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = webProject.Id,
            Name = "Sprint 8: Kanban UX Polish",
            Goal = "Smooth drag-and-drop transitions and live collaborator presence.",
            Status = SprintStatus.Active,
            StartDate = now.AddDays(-3),
            EndDate = now.AddDays(11)
        };

        var globexSprint1 = new Sprint
        {
            Id = Guid.Parse("44444444-4444-4444-4444-444444444404"),
            WorkspaceId = globexWorkspace.Id,
            ProjectId = globexProject.Id,
            Name = "Globex Sprint 1",
            Goal = "Isolated feature pipeline bootstrap.",
            Status = SprintStatus.Active,
            StartDate = now.AddDays(-2),
            EndDate = now.AddDays(12)
        };

        _db.Sprints.AddRange(acmeSprint14, acmeSprint15, webSprint8, globexSprint1);

        // Issues for Core Platform API (including ISSUE-123!)
        var issue120 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555120"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            SprintId = acmeSprint14.Id,
            IssueNumber = 120,
            IssueKey = "ISSUE-120",
            Title = "Implement JWT refresh token rotation with reuse detection",
            Description = "Store SHA-256 hashes of refresh tokens in PostgreSQL and revoke the entire token family if a previously rotated token is replayed.",
            Status = IssueStatus.Done,
            Priority = IssuePriority.Urgent,
            Type = IssueType.Story,
            StoryPoints = 5,
            Labels = ["security", "auth"],
            Position = 1000,
            ReporterId = maya.Id,
            AssigneeId = alex.Id
        };

        var issue121 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555121"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            SprintId = acmeSprint14.Id,
            IssueNumber = 121,
            IssueKey = "ISSUE-121",
            Title = "Enforce EF Core global query filters for multi-tenant isolation",
            Description = "Ensure all tenant-scoped tables automatically filter by the authenticated user's active WorkspaceId.",
            Status = IssueStatus.InReview,
            Priority = IssuePriority.High,
            Type = IssueType.Task,
            StoryPoints = 3,
            Labels = ["multi-tenancy", "ef-core"],
            Position = 1000,
            ReporterId = jordan.Id,
            AssigneeId = maya.Id
        };

        var issue122 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555122"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            SprintId = acmeSprint14.Id,
            IssueNumber = 122,
            IssueKey = "ISSUE-122",
            Title = "Add SignalR BoardHub group authorization per workspace and project",
            Description = "Verify workspace membership before allowing WebSocket clients to join project:{projectId} groups.",
            Status = IssueStatus.Todo,
            Priority = IssuePriority.High,
            Type = IssueType.Story,
            StoryPoints = 5,
            Labels = ["signalr", "realtime"],
            Position = 1000,
            ReporterId = jordan.Id,
            AssigneeId = alex.Id
        };

        var issue123 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555123"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            SprintId = acmeSprint14.Id,
            IssueNumber = 123,
            IssueKey = "ISSUE-123",
            Title = "GitHub webhook HMAC-SHA256 verification & auto-close on Fixes #ISSUE-123",
            Description = "Verify X-Hub-Signature-256 in constant time, parse push commits and merged PRs for 'Fixes #ISSUE-XXX', move issue to Done, and broadcast live via SignalR.",
            Status = IssueStatus.InProgress,
            Priority = IssuePriority.Urgent,
            Type = IssueType.Story,
            StoryPoints = 8,
            Labels = ["github", "webhooks", "automation"],
            Position = 1000,
            ReporterId = maya.Id,
            AssigneeId = alex.Id
        };

        var issue124 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555124"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            SprintId = acmeSprint14.Id,
            IssueNumber = 124,
            IssueKey = "ISSUE-124",
            Title = "Fix Redis cache invalidation race on rapid Kanban column moves",
            Description = "Use per-project atomic version keys in Redis instead of expensive KEYS scans.",
            Status = IssueStatus.InProgress,
            Priority = IssuePriority.Medium,
            Type = IssueType.Bug,
            StoryPoints = 3,
            Labels = ["redis", "caching"],
            Position = 2000,
            ReporterId = alex.Id,
            AssigneeId = jordan.Id
        };

        var issue125 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555125"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            SprintId = acmeSprint14.Id,
            IssueNumber = 125,
            IssueKey = "ISSUE-125",
            Title = "Add server-side pagination metadata to issues filter endpoint",
            Description = "Return TotalCount, Page, PageSize, TotalPages, and X-Cache hit/miss headers.",
            Status = IssueStatus.Todo,
            Priority = IssuePriority.Medium,
            Type = IssueType.Task,
            StoryPoints = 2,
            Labels = ["api", "performance"],
            Position = 2000,
            ReporterId = jordan.Id,
            AssigneeId = maya.Id
        };

        var issue126 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555126"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = coreProject.Id,
            SprintId = acmeSprint15.Id,
            IssueNumber = 126,
            IssueKey = "ISSUE-126",
            Title = "Implement workspace-level audit log export (CSV & JSON)",
            Description = "Allow Admins to export compliance activity logs for SOC2 audits.",
            Status = IssueStatus.Backlog,
            Priority = IssuePriority.Low,
            Type = IssueType.Epic,
            StoryPoints = 8,
            Labels = ["compliance", "export"],
            Position = 1000,
            ReporterId = maya.Id,
            AssigneeId = null
        };

        // Customer Portal UI issues
        var web11 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555201"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = webProject.Id,
            SprintId = webSprint8.Id,
            IssueNumber = 11,
            IssueKey = "WEB-11",
            Title = "Build responsive drag-and-drop Kanban board with optimistic updates",
            Description = "Allow dragging tickets across Backlog, Todo, In Progress, In Review, and Done columns.",
            Status = IssueStatus.InProgress,
            Priority = IssuePriority.High,
            Type = IssueType.Story,
            StoryPoints = 5,
            Labels = ["frontend", "kanban"],
            Position = 1000,
            ReporterId = jordan.Id,
            AssigneeId = alex.Id
        };

        var web12 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555202"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = webProject.Id,
            SprintId = webSprint8.Id,
            IssueNumber = 12,
            IssueKey = "WEB-12",
            Title = "Add keyboard shortcuts and live toast notifications from SignalR",
            Description = "Show non-intrusive toast notifications when teammates move issues or GitHub auto-closes tickets.",
            Status = IssueStatus.Todo,
            Priority = IssuePriority.Medium,
            Type = IssueType.Task,
            StoryPoints = 3,
            Labels = ["ux", "signalr"],
            Position = 1000,
            ReporterId = maya.Id,
            AssigneeId = jordan.Id
        };

        var web13 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555203"),
            WorkspaceId = acmeWorkspace.Id,
            ProjectId = webProject.Id,
            SprintId = webSprint8.Id,
            IssueNumber = 13,
            IssueKey = "WEB-13",
            Title = "Design workspace switcher & role-aware invite flow",
            Description = "Display current RBAC role badge and allow Admins to invite teammates.",
            Status = IssueStatus.Done,
            Priority = IssuePriority.High,
            Type = IssueType.Story,
            StoryPoints = 3,
            Labels = ["rbac", "ui"],
            Position = 1000,
            ReporterId = maya.Id,
            AssigneeId = maya.Id
        };

        // Sandbox issue
        var lab1 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555301"),
            WorkspaceId = sandboxWorkspace.Id,
            ProjectId = sandboxProject.Id,
            SprintId = null,
            IssueNumber = 1,
            IssueKey = "LAB-1",
            Title = "Benchmark SignalR Redis backplane throughput",
            Description = "Evaluate latency across 500 concurrent board connections.",
            Status = IssueStatus.Todo,
            Priority = IssuePriority.Medium,
            Type = IssueType.Task,
            StoryPoints = 3,
            Labels = ["benchmark"],
            Position = 1000,
            ReporterId = alex.Id,
            AssigneeId = maya.Id
        };

        // Globex isolated tenant issues
        var glx1 = new Issue
        {
            Id = Guid.Parse("55555555-5555-5555-5555-555555555401"),
            WorkspaceId = globexWorkspace.Id,
            ProjectId = globexProject.Id,
            SprintId = globexSprint1.Id,
            IssueNumber = 1,
            IssueKey = "GLX-1",
            Title = "Confidential Globex model training pipeline",
            Description = "Must never be visible to Acme Engineering users.",
            Status = IssueStatus.InProgress,
            Priority = IssuePriority.Urgent,
            Type = IssueType.Story,
            StoryPoints = 8,
            Labels = ["ml", "confidential"],
            Position = 1000,
            ReporterId = samira.Id,
            AssigneeId = samira.Id
        };

        _db.Issues.AddRange(issue120, issue121, issue122, issue123, issue124, issue125, issue126, web11, web12, web13, lab1, glx1);

        _db.IssueComments.AddRange(
            new IssueComment
            {
                WorkspaceId = acmeWorkspace.Id,
                IssueId = issue123.Id,
                AuthorId = maya.Id,
                Body = "Make sure the HMAC verification uses constant-time comparison via CryptographicOperations.FixedTimeEquals."
            },
            new IssueComment
            {
                WorkspaceId = acmeWorkspace.Id,
                IssueId = issue123.Id,
                AuthorId = alex.Id,
                Body = "Added support for both push commit messages and merged pull requests matching Fixes #ISSUE-123."
            });

        _db.IssueActivities.AddRange(
            new IssueActivity
            {
                WorkspaceId = acmeWorkspace.Id,
                IssueId = issue123.Id,
                ActorId = maya.Id,
                ActorName = maya.FullName,
                Action = "Created",
                Details = "Created ISSUE-123 in Todo"
            },
            new IssueActivity
            {
                WorkspaceId = acmeWorkspace.Id,
                IssueId = issue123.Id,
                ActorId = alex.Id,
                ActorName = alex.FullName,
                Action = "StatusChanged",
                Details = "Moved ISSUE-123 from Todo to InProgress"
            });

        await _db.SaveChangesAsync(cancellationToken);
    }
}
