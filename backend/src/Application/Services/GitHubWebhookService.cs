using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Services;

public interface IGitHubWebhookService
{
    bool VerifySignature(string rawBody, string? signatureHeader, string secret);
    IReadOnlyList<string> ExtractClosingIssueKeys(string? text);
    Task<GitHubWebhookResult> ProcessWebhookAsync(string eventType, string rawBody, CancellationToken cancellationToken = default);
}

public class GitHubWebhookService : IGitHubWebhookService
{
    private static readonly Regex ClosingPattern = new(
        @"\b(?:fixes|closes|resolves|fix|close|resolve)\s+#([A-Za-z][A-Za-z0-9]*-\d+)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly IAppDbContext _db;
    private readonly ICacheService _cache;
    private readonly IBoardNotifier _notifier;

    public GitHubWebhookService(
        IAppDbContext db,
        ICacheService cache,
        IBoardNotifier notifier)
    {
        _db = db;
        _cache = cache;
        _notifier = notifier;
    }

    public bool VerifySignature(string rawBody, string? signatureHeader, string secret)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) ||
            !signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(secret))
        {
            return false;
        }

        var providedHex = signatureHeader["sha256=".Length..].Trim();
        byte[] providedBytes;
        try
        {
            providedBytes = Convert.FromHexString(providedHex);
        }
        catch (FormatException)
        {
            return false;
        }

        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(rawBody);
        var computedBytes = HMACSHA256.HashData(keyBytes, payloadBytes);

        return CryptographicOperations.FixedTimeEquals(computedBytes, providedBytes);
    }

    public IReadOnlyList<string> ExtractClosingIssueKeys(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        return ClosingPattern.Matches(text)
            .Select(m => m.Groups[1].Value.ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<GitHubWebhookResult> ProcessWebhookAsync(string eventType, string rawBody, CancellationToken cancellationToken = default)
    {
        if (string.Equals(eventType, "ping", StringComparison.OrdinalIgnoreCase))
        {
            return new GitHubWebhookResult("ping", 0, new List<string>(), "Pong! SprintForge GitHub webhook is active.");
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;

        var repoFullName = root.TryGetProperty("repository", out var repoProp) &&
                           repoProp.TryGetProperty("full_name", out var fullNameProp)
            ? fullNameProp.GetString()
            : null;

        var references = new List<(string IssueKey, string Actor, string? PrUrl, string SourceDetails, bool ShouldClose)>();

        if (string.Equals(eventType, "push", StringComparison.OrdinalIgnoreCase))
        {
            var pusher = root.TryGetProperty("pusher", out var pusherProp) && pusherProp.TryGetProperty("name", out var pName)
                ? pName.GetString() ?? "github"
                : "github";

            if (root.TryGetProperty("commits", out var commitsProp) && commitsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var commit in commitsProp.EnumerateArray())
                {
                    var message = commit.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : null;
                    var sha = commit.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                    var shortSha = !string.IsNullOrEmpty(sha) && sha.Length >= 7 ? sha[..7] : sha ?? "commit";
                    var author = commit.TryGetProperty("author", out var authProp) && authProp.TryGetProperty("name", out var aName)
                        ? aName.GetString() ?? pusher
                        : pusher;

                    foreach (var key in ExtractClosingIssueKeys(message))
                    {
                        references.Add((key, author, null, $"commit {shortSha}: {FirstLine(message)}", true));
                    }
                }
            }

            if (root.TryGetProperty("head_commit", out var headCommit) &&
                headCommit.ValueKind == JsonValueKind.Object &&
                references.Count == 0)
            {
                var message = headCommit.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : null;
                foreach (var key in ExtractClosingIssueKeys(message))
                {
                    references.Add((key, pusher, null, $"head commit: {FirstLine(message)}", true));
                }
            }
        }
        else if (string.Equals(eventType, "pull_request", StringComparison.OrdinalIgnoreCase))
        {
            var action = root.TryGetProperty("action", out var actionProp) ? actionProp.GetString() : null;
            if (root.TryGetProperty("pull_request", out var prProp) && prProp.ValueKind == JsonValueKind.Object)
            {
                var title = prProp.TryGetProperty("title", out var tProp) ? tProp.GetString() : null;
                var body = prProp.TryGetProperty("body", out var bProp) ? bProp.GetString() : null;
                var prUrl = prProp.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() : null;
                var prNumber = prProp.TryGetProperty("number", out var numProp) && numProp.TryGetInt32(out var n) ? n : 0;
                var merged = prProp.TryGetProperty("merged", out var mProp) && mProp.ValueKind == JsonValueKind.True;
                var author = prProp.TryGetProperty("user", out var uProp) && uProp.TryGetProperty("login", out var loginProp)
                    ? loginProp.GetString() ?? "github"
                    : "github";

                var combinedText = $"{title}\n{body}";
                var shouldClose = merged ||
                                  (string.Equals(action, "closed", StringComparison.OrdinalIgnoreCase) && merged) ||
                                  string.IsNullOrWhiteSpace(action);

                // If PR closed without merge, only record activity without closing issue.
                if (string.Equals(action, "closed", StringComparison.OrdinalIgnoreCase) && !merged)
                {
                    shouldClose = false;
                }

                foreach (var key in ExtractClosingIssueKeys(combinedText))
                {
                    references.Add((key, author, prUrl, $"PR #{prNumber} ({action ?? "merged"}): {title}", shouldClose));
                }
            }
        }
        else
        {
            return new GitHubWebhookResult(eventType, 0, new List<string>(), $"Ignored unsupported GitHub event '{eventType}'.");
        }

        if (references.Count == 0)
        {
            return new GitHubWebhookResult(eventType, 0, new List<string>(), "No matching 'Fixes #<KEY>-<NUM>' references found.");
        }

        var keys = references.Select(r => r.IssueKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var candidateIssues = await _db.Issues
            .IgnoreQueryFilters()
            .Include(i => i.Project)
            .Include(i => i.Sprint)
            .Include(i => i.Reporter)
            .Include(i => i.Assignee)
            .Include(i => i.Comments)
            .Where(i => keys.Contains(i.IssueKey) && !i.Project.IsArchived)
            .ToListAsync(cancellationToken);

        var updatedKeys = new List<string>();
        var touchedProjects = new HashSet<(Guid WorkspaceId, Guid ProjectId)>();
        var eventsToNotify = new List<(Issue Issue, IssueMovedEventDto? Moved, string Actor, string Details)>();

        foreach (var refItem in references.GroupBy(r => r.IssueKey, StringComparer.OrdinalIgnoreCase))
        {
            var latestRef = refItem.Last();
            var matching = candidateIssues.Where(i => string.Equals(i.IssueKey, refItem.Key, StringComparison.OrdinalIgnoreCase)).ToList();

            // Prefer project bound to matching repository when multiple workspaces happen to use the same key.
            if (!string.IsNullOrWhiteSpace(repoFullName))
            {
                var repoScoped = matching.Where(i =>
                    string.Equals(i.Project.GitHubRepository, repoFullName, StringComparison.OrdinalIgnoreCase)).ToList();
                if (repoScoped.Count > 0)
                {
                    matching = repoScoped;
                }
            }

            foreach (var issue in matching)
            {
                var oldStatus = issue.Status;
                if (!string.IsNullOrWhiteSpace(latestRef.PrUrl))
                {
                    issue.GitHubPrUrl = latestRef.PrUrl;
                }

                IssueMovedEventDto? movedDto = null;
                if (latestRef.ShouldClose && issue.Status != IssueStatus.Done)
                {
                    issue.Status = IssueStatus.Done;
                    issue.UpdatedAt = DateTime.UtcNow;

                    movedDto = new IssueMovedEventDto(
                        issue.Id,
                        issue.IssueKey,
                        issue.ProjectId,
                        oldStatus.ToString(),
                        IssueStatus.Done.ToString(),
                        issue.Position,
                        issue.SprintId,
                        $"GitHub ({latestRef.Actor})",
                        DateTime.UtcNow);
                }

                _db.IssueActivities.Add(new IssueActivity
                {
                    WorkspaceId = issue.WorkspaceId,
                    IssueId = issue.Id,
                    ActorId = null,
                    ActorName = $"GitHub ({latestRef.Actor})",
                    Action = latestRef.ShouldClose ? "GitHubAutoClosed" : "GitHubLinked",
                    Details = latestRef.ShouldClose
                        ? $"Moved {issue.IssueKey} from {oldStatus} to Done via {latestRef.SourceDetails}"
                        : $"Linked {latestRef.SourceDetails}"
                });

                updatedKeys.Add(issue.IssueKey);
                touchedProjects.Add((issue.WorkspaceId, issue.ProjectId));
                eventsToNotify.Add((issue, movedDto, latestRef.Actor, latestRef.SourceDetails));
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        foreach (var (wsId, projId) in touchedProjects)
        {
            await _cache.IncrementVersionAsync($"proj:{projId}:ver", cancellationToken);
            await _cache.RemoveAsync($"ws:{wsId}:projects", cancellationToken);
        }

        foreach (var (issue, moved, actor, details) in eventsToNotify)
        {
            if (moved is not null)
            {
                await _notifier.NotifyIssueMovedAsync(issue.WorkspaceId, issue.ProjectId, moved, cancellationToken);
                await _notifier.NotifyWorkspaceAsync(issue.WorkspaceId, new BoardNotificationDto(
                    "GitHubAutoClosed",
                    $"{issue.IssueKey} marked Done by GitHub",
                    $"GitHub ({actor}) closed {issue.IssueKey} via {details}",
                    issue.ProjectId,
                    issue.Id,
                    issue.IssueKey,
                    DateTime.UtcNow), cancellationToken);
            }
            else
            {
                await _notifier.NotifyIssueUpdatedAsync(issue.WorkspaceId, issue.ProjectId, IssueService.MapIssueDto(issue), cancellationToken);
            }
        }

        var distinctKeys = updatedKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new GitHubWebhookResult(
            eventType,
            distinctKeys.Count,
            distinctKeys,
            distinctKeys.Count > 0
                ? $"Updated {distinctKeys.Count} issue(s): {string.Join(", ", distinctKeys)}"
                : "No matching issues found in any active project.");
    }

    private static string FirstLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var idx = text.IndexOfAny(['\r', '\n']);
        var line = idx >= 0 ? text[..idx] : text;
        return line.Length > 80 ? line[..80] + "..." : line;
    }
}
