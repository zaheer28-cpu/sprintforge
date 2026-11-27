using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using SprintForge.Application.Common.Models;
using SprintForge.Application.DTOs;

namespace SprintForge.IntegrationTests;

public class MultiTenancyIsolationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public MultiTenancyIsolationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UsersOnlySeeDataBelongingToTheirOrganization_AndCrossTenantRequestsAreBlocked()
    {
        var (acmeClient, acmeAuth) = await _factory.CreateAuthenticatedClientAsync("admin@acme.dev", "Admin123!");
        var (globexClient, globexAuth) = await _factory.CreateAuthenticatedClientAsync("globex@globex.dev", "Globex123!");

        var acmeProjects = await acmeClient.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        var globexProjects = await globexClient.GetFromJsonAsync<List<ProjectDto>>("/api/projects");

        acmeProjects.Should().NotContain(p => p.Key == "GLX");
        globexProjects.Should().ContainSingle(p => p.Key == "GLX");

        var globexProjectId = globexProjects!.Single().Id;
        var globexIssues = await globexClient.GetFromJsonAsync<PagedResult<IssueDto>>($"/api/projects/{globexProjectId}/issues");
        var globexIssueId = globexIssues!.Items.Single().Id;

        // Acme admin tries IDOR against Globex project, issue, and workspace members!
        var crossProjectRes = await acmeClient.GetAsync($"/api/projects/{globexProjectId}/issues");
        crossProjectRes.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var crossIssueGet = await acmeClient.GetAsync($"/api/issues/{globexIssueId}");
        crossIssueGet.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var crossIssuePatch = await acmeClient.PatchAsJsonAsync($"/api/issues/{globexIssueId}/status",
            new UpdateIssueStatusRequest("Done"));
        crossIssuePatch.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var crossMembers = await acmeClient.GetAsync($"/api/workspaces/{globexAuth.User.ActiveWorkspaceId}/members");
        crossMembers.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Sending mismatched X-Workspace-Id header must also be rejected with 403!
        using var spoofedReq = new HttpRequestMessage(HttpMethod.Get, "/api/projects");
        spoofedReq.Headers.Add("X-Workspace-Id", globexAuth.User.ActiveWorkspaceId.ToString());
        var spoofedRes = await acmeClient.SendAsync(spoofedReq);
        spoofedRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        acmeAuth.User.ActiveWorkspaceId.Should().NotBe(globexAuth.User.ActiveWorkspaceId);
    }

    [Fact]
    public async Task SwitchWorkspace_UpdatesActiveTenantAndRoleClaims()
    {
        var (mayaClient, mayaAuth) = await _factory.CreateAuthenticatedClientAsync("admin@acme.dev", "Admin123!");
        mayaAuth.User.Role.Should().Be("Admin");

        var sandbox = mayaAuth.User.Workspaces.First(w => w.Slug == "acme-sandbox");
        var switchRes = await mayaClient.PostAsync($"/api/auth/switch-workspace/{sandbox.WorkspaceId}", null);
        switchRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var switchedAuth = await switchRes.Content.ReadFromJsonAsync<AuthResponse>();
        switchedAuth!.User.ActiveWorkspaceId.Should().Be(sandbox.WorkspaceId);
        switchedAuth.User.Role.Should().Be("Developer");

        // Using the Sandbox-scoped JWT, Maya now sees LAB-1 and is blocked from creating projects (Developer role).
        mayaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", switchedAuth.AccessToken);
        var sandboxProjects = await mayaClient.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        sandboxProjects.Should().ContainSingle(p => p.Key == "LAB");

        var createProj = await mayaClient.PostAsJsonAsync("/api/projects", new CreateProjectRequest("Denied In Sandbox", "DENY"));
        createProj.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
