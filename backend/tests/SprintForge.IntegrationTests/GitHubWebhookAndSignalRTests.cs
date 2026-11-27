using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using SprintForge.Application.Common.Models;
using SprintForge.Application.DTOs;

namespace SprintForge.IntegrationTests;

public class GitHubWebhookAndSignalRTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public GitHubWebhookAndSignalRTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GitHubWebhook_WithValidSignature_MovesIssueToDoneAndBroadcastsOverSignalR()
    {
        var (acmeClient, acmeAuth) = await _factory.CreateAuthenticatedClientAsync("admin@acme.dev", "Admin123!");
        var (globexClient, _) = await _factory.CreateAuthenticatedClientAsync("globex@globex.dev", "Globex123!");

        var acmeProjects = await acmeClient.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        var coreProject = acmeProjects!.First(p => p.Key == "ISSUE");

        var globexProjects = await globexClient.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        var globexProject = globexProjects!.First(p => p.Key == "GLX");

        // Ensure ISSUE-123 is currently InProgress before webhook test.
        var issueSearch = await acmeClient.GetFromJsonAsync<PagedResult<IssueDto>>($"/api/projects/{coreProject.Id}/issues?search=ISSUE-123");
        var issue123 = issueSearch!.Items.Single(i => i.IssueKey == "ISSUE-123");
        if (issue123.Status != "InProgress")
        {
            await acmeClient.PatchAsJsonAsync($"/api/issues/{issue123.Id}/status", new UpdateIssueStatusRequest("InProgress"));
        }

        // Connect SignalR HubConnection via TestServer handler!
        var movedTcs = new TaskCompletionSource<IssueMovedEventDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "/hubs/board"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(acmeAuth.AccessToken);
            })
            .Build();

        hubConnection.On<IssueMovedEventDto>("IssueMoved", evt =>
        {
            if (evt.IssueKey == "ISSUE-123")
            {
                movedTcs.TrySetResult(evt);
            }
        });

        await hubConnection.StartAsync();

        // Cross-tenant SignalR join must fail!
        Func<Task> joinForeignBoard = () => hubConnection.InvokeAsync("JoinProjectBoard", globexProject.Id);
        await joinForeignBoard.Should().ThrowAsync<HubException>();

        // Join Acme Core Project board.
        await hubConnection.InvokeAsync("JoinProjectBoard", coreProject.Id);

        // Send unsigned webhook -> 401
        var payload = """
        {
          "repository": { "full_name": "acme/core-platform" },
          "pusher": { "name": "alex-chen" },
          "commits": [
            {
              "id": "9f8e7d6c5b4a3",
              "message": "fix: handle webhook HMAC verification\n\nFixes #ISSUE-123",
              "author": { "name": "Alex Chen" }
            }
          ]
        }
        """;

        var anonClient = _factory.CreateClient();
        var unauthorizedReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/github")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        unauthorizedReq.Headers.Add("X-GitHub-Event", "push");
        var unauthorizedRes = await anonClient.SendAsync(unauthorizedReq);
        unauthorizedRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Send properly HMAC-SHA256 signed GitHub webhook!
        var sigBytes = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(CustomWebApplicationFactory.WebhookSecret),
            Encoding.UTF8.GetBytes(payload));
        var signature = "sha256=" + Convert.ToHexString(sigBytes).ToLowerInvariant();

        var signedReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/github")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        signedReq.Headers.Add("X-GitHub-Event", "push");
        signedReq.Headers.Add("X-Hub-Signature-256", signature);

        var signedRes = await anonClient.SendAsync(signedReq);
        signedRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var webhookResult = await signedRes.Content.ReadFromJsonAsync<GitHubWebhookResult>();
        webhookResult!.UpdatedIssueKeys.Should().Contain("ISSUE-123");

        // Verify SignalR broadcasted the live movement to Done!
        var liveEvent = await movedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        liveEvent.IssueKey.Should().Be("ISSUE-123");
        liveEvent.NewStatus.Should().Be("Done");

        // Verify persisted state in API.
        var refreshedIssue = await acmeClient.GetFromJsonAsync<IssueDetailDto>($"/api/issues/{issue123.Id}");
        refreshedIssue!.Status.Should().Be("Done");
        refreshedIssue.Activities.Should().Contain(a => a.Action == "GitHubAutoClosed");

        await hubConnection.DisposeAsync();
    }
}
