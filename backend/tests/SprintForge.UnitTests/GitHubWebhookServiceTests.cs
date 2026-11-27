using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;
using SprintForge.Infrastructure.Caching;
using SprintForge.Infrastructure.Persistence;

namespace SprintForge.UnitTests;

public class GitHubWebhookServiceTests
{
    private static (AppDbContext Db, GitHubWebhookService Service, Mock<IBoardNotifier> Notifier) CreateSut()
    {
        var tenant = new Mock<ITenantContext>();
        tenant.SetupGet(t => t.HasWorkspace).Returns(false);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var db = new AppDbContext(options, tenant.Object);
        var cache = new RedisCacheService(new MemoryCache(new MemoryCacheOptions()), NullLogger<RedisCacheService>.Instance);
        var notifier = new Mock<IBoardNotifier>();
        var service = new GitHubWebhookService(db, cache, notifier.Object);
        return (db, service, notifier);
    }

    [Fact]
    public void VerifySignature_ValidatesHmacSha256InConstantTime()
    {
        var (_, service, _) = CreateSut();
        const string secret = "top-secret";
        const string body = "{\"zen\":\"Keep it logically awesome.\"}";

        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body));
        var validHeader = "sha256=" + Convert.ToHexString(hash).ToLowerInvariant();

        service.VerifySignature(body, validHeader, secret).Should().BeTrue();
        service.VerifySignature(body + " ", validHeader, secret).Should().BeFalse();
        service.VerifySignature(body, "sha256=deadbeef", secret).Should().BeFalse();
        service.VerifySignature(body, null, secret).Should().BeFalse();
    }

    [Fact]
    public void ExtractClosingIssueKeys_FindsAllSupportedKeywords()
    {
        var (_, service, _) = CreateSut();
        var keys = service.ExtractClosingIssueKeys("Implemented feature. Fixes #ISSUE-123, closes #web-42 and Resolves #GLX-9");
        keys.Should().BeEquivalentTo(["ISSUE-123", "WEB-42", "GLX-9"]);
    }

    [Fact]
    public async Task ProcessWebhookAsync_PushCommitWithFixes_MovesIssueToDoneAndNotifies()
    {
        var (db, service, notifier) = CreateSut();

        var user = new User { Email = "dev@acme.dev", FullName = "Alex", PasswordHash = "x" };
        var ws = new Workspace { Name = "Acme", Slug = "acme" };
        var project = new Project { WorkspaceId = ws.Id, Name = "Core", Key = "ISSUE", GitHubRepository = "acme/core" };
        var issue = new Issue
        {
            WorkspaceId = ws.Id,
            ProjectId = project.Id,
            IssueNumber = 123,
            IssueKey = "ISSUE-123",
            Title = "Webhook integration",
            Status = IssueStatus.InProgress,
            ReporterId = user.Id
        };

        db.Users.Add(user);
        db.Workspaces.Add(ws);
        db.Projects.Add(project);
        db.Issues.Add(issue);
        await db.SaveChangesAsync();

        var payload = """
        {
          "repository": { "full_name": "acme/core" },
          "pusher": { "name": "alex-chen" },
          "commits": [
            {
              "id": "abcdef1234567",
              "message": "feat: add hmac verification\n\nFixes #ISSUE-123",
              "author": { "name": "Alex Chen" }
            }
          ]
        }
        """;

        var result = await service.ProcessWebhookAsync("push", payload);

        result.IssuesUpdated.Should().Be(1);
        result.UpdatedIssueKeys.Should().ContainSingle("ISSUE-123");

        var updated = await db.Issues.IgnoreQueryFilters().SingleAsync(i => i.Id == issue.Id);
        updated.Status.Should().Be(IssueStatus.Done);

        var activity = await db.IssueActivities.IgnoreQueryFilters().SingleAsync(a => a.IssueId == issue.Id);
        activity.Action.Should().Be("GitHubAutoClosed");

        notifier.Verify(n => n.NotifyIssueMovedAsync(
            ws.Id,
            project.Id,
            It.Is<IssueMovedEventDto>(m => m.IssueKey == "ISSUE-123" && m.NewStatus == "Done"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessWebhookAsync_ClosedUnmergedPr_LinksWithoutClosingIssue()
    {
        var (db, service, notifier) = CreateSut();

        var user = new User { Email = "dev@acme.dev", FullName = "Alex", PasswordHash = "x" };
        var ws = new Workspace { Name = "Acme", Slug = "acme" };
        var project = new Project { WorkspaceId = ws.Id, Name = "Core", Key = "ISSUE" };
        var issue = new Issue
        {
            WorkspaceId = ws.Id,
            ProjectId = project.Id,
            IssueNumber = 99,
            IssueKey = "ISSUE-99",
            Title = "Do not auto-close on abandoned PR",
            Status = IssueStatus.InProgress,
            ReporterId = user.Id
        };
        db.AddRange(user, ws, project, issue);
        await db.SaveChangesAsync();

        var payload = """
        {
          "action": "closed",
          "pull_request": {
            "number": 44,
            "merged": false,
            "title": "WIP Fixes #ISSUE-99",
            "html_url": "https://github.com/acme/core/pull/44",
            "user": { "login": "alex" }
          }
        }
        """;

        await service.ProcessWebhookAsync("pull_request", payload);

        var refreshed = await db.Issues.IgnoreQueryFilters().SingleAsync(i => i.Id == issue.Id);
        refreshed.Status.Should().Be(IssueStatus.InProgress);
        refreshed.GitHubPrUrl.Should().Be("https://github.com/acme/core/pull/44");
        notifier.Verify(n => n.NotifyIssueMovedAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<IssueMovedEventDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
