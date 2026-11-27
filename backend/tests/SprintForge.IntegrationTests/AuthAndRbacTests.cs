using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using SprintForge.Application.DTOs;

namespace SprintForge.IntegrationTests;

public class AuthAndRbacTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AuthAndRbacTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RegisterAndRefreshRotation_SetsHttpOnlyCookie_AndDetectsTokenReuse()
    {
        var client = _factory.CreateCookieClient();
        var email = $"founder-{Guid.NewGuid():N}@sprintforge.dev";

        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass1!", "Ada Lovelace", "Analytical Engine"));

        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var setCookie = registerRes.Headers.GetValues("Set-Cookie").First();
        setCookie.Should().Contain("sprintforge_refresh_token=");
        setCookie.Should().Contain("httponly", Exactly.Once());

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        auth!.User.Role.Should().Be("Admin");

        // Capture initial refresh cookie manually to simulate replay attack later.
        var initialCookiePair = setCookie.Split(';')[0];

        // Perform legitimate refresh rotation (cookie client holds updated cookie after this).
        var refresh1 = await client.PostAsync("/api/auth/refresh", null);
        refresh1.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshedAuth = await refresh1.Content.ReadFromJsonAsync<AuthResponse>();
        refreshedAuth!.AccessToken.Should().NotBe(auth.AccessToken);

        // Replay the OLD refresh cookie using a clean client -> reuse detection must reject with 401.
        var attackerClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });
        attackerClient.DefaultRequestHeaders.Add("Cookie", initialCookiePair);
        var replayRes = await attackerClient.PostAsync("/api/auth/refresh", null);
        replayRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Legitimate client's newer token in the same family must ALSO be revoked now!
        var afterBreachRes = await client.PostAsync("/api/auth/refresh", null);
        afterBreachRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RbacPolicies_EnforceAdminProjectManagerAndDeveloperRoles()
    {
        var (devClient, devAuth) = await _factory.CreateAuthenticatedClientAsync("dev@acme.dev", "Dev123!");
        var (pmClient, pmAuth) = await _factory.CreateAuthenticatedClientAsync("pm@acme.dev", "Manager123!");
        var (adminClient, adminAuth) = await _factory.CreateAuthenticatedClientAsync("admin@acme.dev", "Admin123!");

        var workspaceId = adminAuth.User.ActiveWorkspaceId;
        var projects = await adminClient.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        var coreProject = projects!.First(p => p.Key == "ISSUE");

        // Developer CANNOT invite workspace members (Admin only) or create projects (Admin,ProjectManager).
        var devInvite = await devClient.PostAsJsonAsync($"/api/workspaces/{workspaceId}/invite",
            new InviteMemberRequest("newbie@acme.dev", "Developer"));
        devInvite.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var devCreateProj = await devClient.PostAsJsonAsync("/api/projects",
            new CreateProjectRequest("Blocked Project", "BLK"));
        devCreateProj.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // ProjectManager CAN create a project, CANNOT invite workspace members (Admin only).
        var pmInvite = await pmClient.PostAsJsonAsync($"/api/workspaces/{workspaceId}/invite",
            new InviteMemberRequest("newbie@acme.dev", "Developer"));
        pmInvite.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var pmCreateProj = await pmClient.PostAsJsonAsync("/api/projects",
            new CreateProjectRequest("PM Managed Service", $"PM{Random.Shared.Next(10, 99)}"));
        pmCreateProj.StatusCode.Should().Be(HttpStatusCode.Created);

        // Developer CAN create an issue and update status, CANNOT delete an issue.
        var devCreateIssue = await devClient.PostAsJsonAsync($"/api/projects/{coreProject.Id}/issues",
            new CreateIssueRequest("Developer created ticket", "Testing RBAC", "Todo", "Medium", "Task"));
        devCreateIssue.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdIssue = await devCreateIssue.Content.ReadFromJsonAsync<IssueDto>();

        var devDeleteIssue = await devClient.DeleteAsync($"/api/issues/{createdIssue!.Id}");
        devDeleteIssue.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin CAN invite members and delete issues.
        var inviteRes = await adminClient.PostAsJsonAsync($"/api/workspaces/{workspaceId}/invite",
            new InviteMemberRequest($"invited-{Guid.NewGuid():N}@acme.dev", "Developer"));
        inviteRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var adminDelete = await adminClient.DeleteAsync($"/api/issues/{createdIssue.Id}");
        adminDelete.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
