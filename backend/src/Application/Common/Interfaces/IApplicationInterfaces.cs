using Microsoft.EntityFrameworkCore;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<Workspace> Workspaces { get; }
    DbSet<WorkspaceMembership> WorkspaceMemberships { get; }
    DbSet<WorkspaceInvitation> WorkspaceInvitations { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Project> Projects { get; }
    DbSet<Sprint> Sprints { get; }
    DbSet<Issue> Issues { get; }
    DbSet<IssueComment> IssueComments { get; }
    DbSet<IssueActivity> IssueActivities { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface ITenantContext
{
    Guid? UserId { get; }
    string? UserEmail { get; }
    string? UserName { get; }
    Guid WorkspaceId { get; }
    bool HasWorkspace { get; }
    WorkspaceRole? Role { get; }

    void SetContext(Guid userId, string email, string fullName, Guid workspaceId, WorkspaceRole role);
    void Clear();
}

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
    Task<long> GetVersionAsync(string scopeKey, CancellationToken cancellationToken = default);
    Task<long> IncrementVersionAsync(string scopeKey, CancellationToken cancellationToken = default);
}

public interface IJwtTokenGenerator
{
    (string Token, DateTime ExpiresAt) GenerateAccessToken(User user, Guid workspaceId, WorkspaceRole role);
    string GenerateRefreshToken();
    string HashToken(string token);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}
