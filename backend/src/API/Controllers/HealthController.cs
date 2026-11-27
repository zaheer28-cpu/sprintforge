using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SprintForge.Infrastructure.Persistence;
using StackExchange.Redis;

namespace SprintForge.API.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConnectionMultiplexer? _redis;

    public HealthController(AppDbContext db, IConnectionMultiplexer? redis = null)
    {
        _db = db;
        _redis = redis;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Check(CancellationToken cancellationToken)
    {
        var dbHealthy = await _db.Database.CanConnectAsync(cancellationToken);
        var redisHealthy = _redis is not null && _redis.IsConnected;

        if (!dbHealthy)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                status = "Unhealthy",
                database = "Disconnected",
                redis = redisHealthy ? "Connected" : "FallbackMemory",
                timestamp = DateTime.UtcNow
            });
        }

        return Ok(new
        {
            status = "Healthy",
            database = "Connected",
            redis = redisHealthy ? "Connected" : "FallbackMemory",
            timestamp = DateTime.UtcNow
        });
    }
}
