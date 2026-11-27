using SprintForge.Domain.Common;
using SprintForge.Domain.Enums;

namespace SprintForge.Domain.Entities;

public class Issue : BaseEntity, ITenantScoped
{
    public Guid WorkspaceId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? SprintId { get; set; }
    public int IssueNumber { get; set; }
    public string IssueKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public IssueStatus Status { get; set; } = IssueStatus.Todo;
    public IssuePriority Priority { get; set; } = IssuePriority.Medium;
    public IssueType Type { get; set; } = IssueType.Task;
    public int? StoryPoints { get; set; }
    public List<string> Labels { get; set; } = new();
    public double Position { get; set; } = 1000;
    public Guid ReporterId { get; set; }
    public Guid? AssigneeId { get; set; }
    public DateTime? DueDate { get; set; }
    public string? GitHubPrUrl { get; set; }

    public Workspace Workspace { get; set; } = null!;
    public Project Project { get; set; } = null!;
    public Sprint? Sprint { get; set; }
    public User Reporter { get; set; } = null!;
    public User? Assignee { get; set; }
    public ICollection<IssueComment> Comments { get; set; } = new List<IssueComment>();
    public ICollection<IssueActivity> Activities { get; set; } = new List<IssueActivity>();
}

public class IssueComment : BaseEntity, ITenantScoped
{
    public Guid WorkspaceId { get; set; }
    public Guid IssueId { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;

    public Issue Issue { get; set; } = null!;
    public User Author { get; set; } = null!;
}

public class IssueActivity : BaseEntity, ITenantScoped
{
    public Guid WorkspaceId { get; set; }
    public Guid IssueId { get; set; }
    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;

    public Issue Issue { get; set; } = null!;
    public User? Actor { get; set; }
}
