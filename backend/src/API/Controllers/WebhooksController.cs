using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;

namespace SprintForge.API.Controllers;

[ApiController]
[Route("api/webhooks")]
public class WebhooksController : ControllerBase
{
    private readonly IGitHubWebhookService _webhookService;
    private readonly IConfiguration _configuration;

    public WebhooksController(IGitHubWebhookService webhookService, IConfiguration configuration)
    {
        _webhookService = webhookService;
        _configuration = configuration;
    }

    [HttpPost("github")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GitHubWebhookResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> HandleGitHubWebhook(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);

        var secret = _configuration["GitHub:WebhookSecret"] ?? string.Empty;
        var signature = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();

        if (!_webhookService.VerifySignature(rawBody, signature, secret))
        {
            throw new UnauthorizedException("Invalid or missing GitHub webhook signature (X-Hub-Signature-256).");
        }

        var eventType = Request.Headers["X-GitHub-Event"].FirstOrDefault() ?? "push";
        var result = await _webhookService.ProcessWebhookAsync(eventType, rawBody, cancellationToken);
        return Ok(result);
    }
}
