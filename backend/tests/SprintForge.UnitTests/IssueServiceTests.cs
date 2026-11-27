using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;
using SprintForge.Application.Validators;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;
using SprintForge.Infrastructure.Caching;
using SprintForge.Infrastructure.Persistence;

namespace SprintForge.UnitTests;

public class IssueServiceTests
{
    private static (AppDbContext Db, IssueService Service, Mock<ITenantContext> Tenant, Mock<IBoardNotifier> Notifier) CreateSut(Guid workspaceId, Guid userId)
    {
        var tenant = new Mock<ITenantContext>();
        tenant.SetupGet(t => t.WorkspaceId).Returns(workspaceId);
        tenant.SetupGet(t => t.HasWorkspace).Returns(true);
        tenant.SetupGet(t => t.UserId).Returns(userId);
        tenant.SetupGet(t => t.UserName).Returns("Test User");
        tenant.SetupGet(t => t.Role).Returns(WorkspaceRole.Developer);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var db = new AppDbContext(options, tenant.Object);
        var cache = new RedisCacheService(new MemoryCache(new MemoryCacheOptions()), NullLogger<RedisCacheService>.Instance);
        var notifier = new Mock<IBoardNotifier>();

        var service = new IssueService(
            db,
            tenant.Object,
            cache,
            notifier.Object,
            new CreateIssueRequestValidator(),
            new UpdateIssueRequestValidator(),
            new UpdateIssueStatusRequestValidator(),
            new CreateCommentRequestValidator());

        return (db, service, tenant, notifier);
    }

    [Fact]
    public async Task GetProjectIssuesAsync_UsesVersionedCache_AndInvalidatesOnStatusUpdate()
    {
        var wsId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var (db, service, _, notifier) = CreateSut(wsId, userId);

        var user = new User { Id = userId, Email = "dev@acme.dev", FullName = "Dev", PasswordHash = "h" };
        var ws = new Workspace { Id = wsId, Name = "Acme", Slug = "acme" };
        var project = new Project { WorkspaceId = wsId, Name = "API", Key = "API", NextIssueNumber = 2 };
        var issue = new Issue
        {
            WorkspaceId = wsId,
            ProjectId = project.Id,
            IssueNumber = 1,
            IssueKey = "API-1",
            Title = "Initial issue",
            Status = IssueStatus.Todo,
            ReporterId = userId
        };
        db.AddRange(user, ws, project, issue);
        await db.SaveChangesAsync();

        var first = await service.GetProjectIssuesAsync(project.Id, new IssueFilterQuery());
        first.CacheHit.Should().BeFalse();
        first.Result.Items.Should().ContainSingle(i => i.Status == "Todo");

        var second = await service.GetProjectIssuesAsync(project.Id, new IssueFilterQuery());
        second.CacheHit.Should().BeTrue();

        await service.UpdateIssueStatusAsync(issue.Id, new UpdateIssueStatusRequest("InProgress"));

        var third = await service.GetProjectIssuesAsync(project.Id, new IssueFilterQuery());
        third.CacheHit.Should().BeFalse();
        third.Result.Items.Should().ContainSingle(i => i.Status == "InProgress");

        notifier.Verify(n => n.NotifyIssueMovedAsync(
            wsId,
            project.Id,
            It.Is<IssueMovedEventDto>(m => m.OldStatus == "Todo" && m.NewStatus == "InProgress"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetProjectIssuesAsync_ThrowsNotFound_ForForeignWorkspaceProject()
    {
        var wsId = Guid.NewGuid();
        var foreignWsId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var (db, service, _, _) = CreateSut(wsId, userId);

        var foreignWs = new Workspace { Id = foreignWsId, Name = "Globex", Slug = "globex" };
        var foreignProject = new Project { WorkspaceId = foreignWsId, Name = "Secret", Key = "SEC" };
        db.AddRange(foreignWs, foreignProject);
        await db.SaveChangesAsync();

        Func<Task> act = () => service.GetProjectIssuesAsync(foreignProject.Id, new IssueFilterQuery());
        await act.Should().ThrowAsync<NotFoundException>();
    }
}
