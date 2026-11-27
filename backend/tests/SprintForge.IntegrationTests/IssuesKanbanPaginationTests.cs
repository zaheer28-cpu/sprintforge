using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using SprintForge.Application.Common.Models;
using SprintForge.Application.DTOs;

namespace SprintForge.IntegrationTests;

public class IssuesKanbanPaginationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public IssuesKanbanPaginationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetProjectIssues_SupportsFilteringSortingPaginationAndCaching()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync("pm@acme.dev", "Manager123!");
        var projects = await client.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        var coreProject = projects!.First(p => p.Key == "ISSUE");

        // Filter by status=InProgress & sortBy=issueNumber desc & page=1&pageSize=1
        var firstCall = await client.GetAsync($"/api/projects/{coreProject.Id}/issues?status=InProgress&sortBy=issueNumber&sortDir=desc&page=1&pageSize=1");
        firstCall.StatusCode.Should().Be(HttpStatusCode.OK);
        firstCall.Headers.GetValues("X-Cache").First().Should().Be("MISS");

        var page1 = await firstCall.Content.ReadFromJsonAsync<PagedResult<IssueDto>>();
        page1!.Page.Should().Be(1);
        page1.PageSize.Should().Be(1);
        page1.TotalCount.Should().BeGreaterOrEqualTo(2);
        page1.HasNextPage.Should().BeTrue();
        page1.Items.Should().ContainSingle();

        // Second identical call hits cache!
        var secondCall = await client.GetAsync($"/api/projects/{coreProject.Id}/issues?status=InProgress&sortBy=issueNumber&sortDir=desc&page=1&pageSize=1");
        secondCall.Headers.GetValues("X-Cache").First().Should().Be("HIT");

        // Mutating an issue invalidates project cache version.
        var issueToMove = page1.Items[0];
        var patchRes = await client.PatchAsJsonAsync($"/api/issues/{issueToMove.Id}/status",
            new UpdateIssueStatusRequest("InReview", 500));
        patchRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var afterMutationCall = await client.GetAsync($"/api/projects/{coreProject.Id}/issues?status=InProgress&sortBy=issueNumber&sortDir=desc&page=1&pageSize=1");
        afterMutationCall.Headers.GetValues("X-Cache").First().Should().Be("MISS");
    }

    [Fact]
    public async Task SprintLifecycle_StartAndCompleteRollsOverUnfinishedIssues()
    {
        var (pmClient, _) = await _factory.CreateAuthenticatedClientAsync("pm@acme.dev", "Manager123!");
        var projRes = await pmClient.PostAsJsonAsync("/api/projects",
            new CreateProjectRequest("Sprint Lifecycle Project", $"SPR{Random.Shared.Next(10, 99)}"));
        projRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = (await projRes.Content.ReadFromJsonAsync<ProjectDto>())!;

        var sprintRes = await pmClient.PostAsJsonAsync($"/api/projects/{project.Id}/sprints",
            new CreateSprintRequest("Sprint Alpha", "Ship MVP"));
        sprintRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var sprint = (await sprintRes.Content.ReadFromJsonAsync<SprintDto>())!;

        var startRes = await pmClient.PatchAsync($"/api/sprints/{sprint.Id}/start", null);
        startRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var issueRes = await pmClient.PostAsJsonAsync($"/api/projects/{project.Id}/issues",
            new CreateIssueRequest("Unfinished ticket", null, "Todo", "High", "Task", 3, null, sprint.Id));
        var issue = (await issueRes.Content.ReadFromJsonAsync<IssueDto>())!;

        var completeRes = await pmClient.PatchAsJsonAsync($"/api/sprints/{sprint.Id}/complete", new CompleteSprintRequest(null));
        completeRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var completedSprint = await completeRes.Content.ReadFromJsonAsync<SprintDto>();
        completedSprint!.Status.Should().Be("Completed");

        var refreshedIssue = await pmClient.GetFromJsonAsync<IssueDetailDto>($"/api/issues/{issue.Id}");
        refreshedIssue!.SprintId.Should().BeNull();
        refreshedIssue.Status.Should().Be("Backlog");
    }
}
