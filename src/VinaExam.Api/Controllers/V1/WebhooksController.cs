using System.Security.Cryptography;
using System.Text;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VinaExam.Application.Features.Billing;
using VinaExam.Infrastructure.Billing;

namespace VinaExam.Api.Controllers.V1;

/// <summary>External payment gateway webhooks (SePay bank transfer auto-reconciliation).</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/webhooks")]
[Produces("application/json")]
public sealed class WebhooksController(
    ISender sender,
    IOptions<BillingOptions> billingOptions) : ControllerBase
{
    /// <summary>Payload shape sent by SePay when an incoming bank transfer occurs.</summary>
    public sealed record SePayWebhookPayload(
        string Id,
        string? Gateway,
        DateTimeOffset? TransactionDate,
        string? AccountNumber,
        string Content,
        string? TransferType,
        decimal TransferAmount,
        string? ReferenceCode);

    /// <summary>
    /// Receives a SePay bank-transfer webhook. Authenticates via <c>Authorization: Apikey &lt;secret&gt;</c>
    /// (constant-time comparison) and reconciles the matching invoice idempotently.
    /// </summary>
    [HttpPost("sepay")]
    [AllowAnonymous]
    [ProducesResponseType<SePayWebhookResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SePayWebhookResult>> ReceiveSePay(
        [FromBody] SePayWebhookPayload payload,
        CancellationToken cancellationToken)
    {
        if (!IsValidSePayApiKey(Request.Headers.Authorization.ToString(), billingOptions.Value.SePayApiKey))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Invalid webhook API key.",
            });
        }

        // Only reconcile incoming ("in") transfers; ignore outgoing transfers if present.
        if (!string.IsNullOrWhiteSpace(payload.TransferType)
            && !string.Equals(payload.TransferType, "in", StringComparison.OrdinalIgnoreCase))
        {
            return Ok(new SePayWebhookResult(false, false, null, "Ignored outgoing transfer."));
        }

        var externalId = !string.IsNullOrWhiteSpace(payload.ReferenceCode) ? payload.ReferenceCode : payload.Id;
        var result = await sender.Send(
            new SePayWebhookCommand(
                externalId,
                payload.TransferAmount,
                payload.Content,
                payload.Gateway,
                payload.AccountNumber,
                payload.TransactionDate),
            cancellationToken);

        return Ok(result);
    }

    private static bool IsValidSePayApiKey(string authorizationHeader, string expectedKey)
    {
        if (string.IsNullOrWhiteSpace(expectedKey) || string.IsNullOrWhiteSpace(authorizationHeader))
        {
            return false;
        }

        const string prefix = "Apikey ";
        if (!authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var provided = authorizationHeader[prefix.Length..].Trim();
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
        return providedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}
