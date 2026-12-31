using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZAYNA.Infrastructure.WhatsApp;

namespace Zayna.API.Controllers
{
    /// <summary>Called by Meta. Public, so every POST must carry a valid app-secret signature.</summary>
    [AllowAnonymous]
    [ApiController]
    [Route("api/webhooks/whatsapp")]
    public class WhatsAppWebhookController : ControllerBase
    {
        private const int MaxBodyBytes = 3 * 1024 * 1024;
        private readonly IConfiguration _config;
        private readonly WebhookIngest _ingest;
        private readonly ILogger<WhatsAppWebhookController> _logger;
        public WhatsAppWebhookController(IConfiguration config, WebhookIngest ingest, ILogger<WhatsAppWebhookController> logger)
        { _config = config; _ingest = ingest; _logger = logger; }

        [HttpGet]
        public IActionResult Verify([FromQuery(Name = "hub.mode")] string? mode,
            [FromQuery(Name = "hub.verify_token")] string? token, [FromQuery(Name = "hub.challenge")] string? challenge)
        {
            var expected = _config["WhatsApp:VerifyToken"];
            if (mode != "subscribe" || string.IsNullOrEmpty(expected) || token == null ||
                !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(expected)))
                return StatusCode(403);
            return Content(challenge ?? "", "text/plain");
        }

        [HttpPost]
        [RequestSizeLimit(MaxBodyBytes)]
        public async Task<IActionResult> Receive(CancellationToken ct)
        {
            using var buffer = new MemoryStream();
            await Request.Body.CopyToAsync(buffer, ct);
            var body = buffer.ToArray();
            if (!WebhookSignature.IsValid(body, Request.Headers["X-Hub-Signature-256"].FirstOrDefault(), _config["WhatsApp:AppSecret"]))
                return Unauthorized();
            try { await _ingest.StoreAsync(body, ct); }
            catch (JsonException) { return BadRequest(); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Not left to the global handler, which logs messages that can quote contact ids. 500 makes Meta retry.
                _logger.LogError("Webhook storage failed: {Error}", ex.GetType().Name);
                return StatusCode(500);
            }
            return Ok(); // Replies are produced by WhatsAppWorker, so Meta is answered quickly.
        }
    }
}
