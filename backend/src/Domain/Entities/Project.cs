using SprintForge.Domain.Common;

namespace SprintForge.Domain.Entities;

public class Project : BaseEntity, ITenantScoped
{
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? GitHubRepository { get; set; }
    public int NextIssueNumber { get; set; } = 1;
    public bool IsArchived { get; set; }

    public Workspace Workspace { get; set; } = null!;
    public ICollection<Sprint> Sprints { get; set; } = new List<Sprint>();
    public ICollection<Issue> Issues { get; set; } = new List<Issue>();
}
