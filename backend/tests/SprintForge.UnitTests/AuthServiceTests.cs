using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;
using SprintForge.Application.Validators;
using SprintForge.Infrastructure.Auth;
using SprintForge.Infrastructure.Caching;
using SprintForge.Infrastructure.Persistence;

namespace SprintForge.UnitTests;

public class AuthServiceTests
{
    private static (AppDbContext Db, AuthService Service) CreateSut()
    {
        var tenant = new Mock<ITenantContext>();
        tenant.SetupGet(t => t.HasWorkspace).Returns(false);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var db = new AppDbContext(options, tenant.Object);
        var jwt = new JwtTokenGenerator(Options.Create(new JwtOptions
        {
            Issuer = "SprintForgeTest",
            Audience = "SprintForgeTest",
            Secret = "super-secret-unit-test-signing-key-32-chars!!",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        }));
        var hasher = new BCryptPasswordHasher();

        var service = new AuthService(
            db,
            hasher,
            jwt,
            new RegisterRequestValidator(),
            new LoginRequestValidator());

        return (db, service);
    }

    [Fact]
    public async Task RegisterAsync_CreatesAdminUserAndDefaultWorkspace_WithHashedRefreshToken()
    {
        var (db, service) = CreateSut();

        var result = await service.RegisterAsync(
            new RegisterRequest("founder@acme.io", "SecurePass1!", "Elena Vance", "Vance Labs"),
            "127.0.0.1");

        result.Response.AccessToken.Should().NotBeNullOrWhiteSpace();
        result.Response.User.Role.Should().Be("Admin");
        result.Response.User.Workspaces.Should().ContainSingle(w => w.Name == "Vance Labs");

        var storedToken = await db.RefreshTokens.SingleAsync();
        storedToken.TokenHash.Should().NotBe(result.RefreshToken);
        storedToken.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task RefreshTokenAsync_DetectsTokenReuse_AndRevokesEntireFamily()
    {
        var (db, service) = CreateSut();

        var registered = await service.RegisterAsync(
            new RegisterRequest("user@acme.io", "SecurePass1!", "Sam User", "Sam Org"),
            "127.0.0.1");

        var rotated = await service.RefreshTokenAsync(registered.RefreshToken, "127.0.0.1");
        rotated.RefreshToken.Should().NotBe(registered.RefreshToken);

        // Replay the OLD refresh token -> reuse detection!
        Func<Task> replayOld = () => service.RefreshTokenAsync(registered.RefreshToken, "127.0.0.1");
        await replayOld.Should().ThrowAsync<UnauthorizedException>()
            .WithMessage("*reuse detected*");

        // Now even the NEW rotated token must be revoked!
        Func<Task> useRotatedAfterBreach = () => service.RefreshTokenAsync(rotated.RefreshToken, "127.0.0.1");
        await useRotatedAfterBreach.Should().ThrowAsync<UnauthorizedException>();

        var allTokens = await db.RefreshTokens.ToListAsync();
        allTokens.Should().OnlyContain(t => t.RevokedAt != null);
    }
}
