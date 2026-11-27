namespace SprintForge.Domain.Enums;

public enum WorkspaceRole
{
    Admin = 0,
    ProjectManager = 1,
    Developer = 2
}

public enum IssueStatus
{
    Backlog = 0,
    Todo = 1,
    InProgress = 2,
    InReview = 3,
    Done = 4
}

public enum IssuePriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Urgent = 3
}

public enum IssueType
{
    Task = 0,
    Bug = 1,
    Story = 2,
    Epic = 3
}

public enum SprintStatus
{
    Planned = 0,
    Active = 1,
    Completed = 2
}

public enum InvitationStatus
{
    Pending = 0,
    Accepted = 1,
    Expired = 2,
    Revoked = 3
}
