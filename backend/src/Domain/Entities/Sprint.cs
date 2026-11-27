using SprintForge.Domain.Common;
using SprintForge.Domain.Enums;

namespace SprintForge.Domain.Entities;

public class Sprint : BaseEntity, ITenantScoped
{
    public Guid WorkspaceId { get; set; }
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Goal { get; set; }
    public SprintStatus Status { get; set; } = SprintStatus.Planned;
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }

    public Workspace Workspace { get; set; } = null!;
    public Project Project { get; set; } = null!;
    public ICollection<Issue> Issues { get; set; } = new List<Issue>();
}
