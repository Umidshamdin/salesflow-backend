using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Security;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;
using SalesFlow.Infrastructure.Persistence;

namespace SalesFlow.Api.Controllers;

[ApiController, Authorize, Route("api/invitations")]
public sealed class InvitationsController : ControllerBase
{
    private readonly SalesFlowDbContext _db;
    private readonly AccessGuard _guard;
    private readonly IConfiguration _config;
    public InvitationsController(SalesFlowDbContext db, AccessGuard guard, IConfiguration config) => (_db, _guard, _config) = (db, guard, config);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var a = await _guard.RequireAsync(ct, MemberRole.Owner, MemberRole.Admin);
        var items = await _db.TenantInvitations.AsNoTracking().Where(x => x.TenantId == a.TenantId).OrderByDescending(x => x.CreatedAt).Take(100).Select(x => new { x.Id, x.Email, x.Role, x.ExpiresAt, x.AcceptedAt, x.RevokedAt }).ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Create(CreateInvitationRequest req, CancellationToken ct)
    {
        var a = await _guard.RequireAsync(ct, MemberRole.Owner, MemberRole.Admin);
        if (req.Role is not (MemberRole.Admin or MemberRole.Manager or MemberRole.Sales) || (a.Role == MemberRole.Admin && req.Role == MemberRole.Admin)) throw new ForbiddenException("Role is not permitted.");
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var invitation = new TenantInvitation(a.TenantId, req.Email, Hash(token), req.Role, a.MemberId);
        _db.TenantInvitations.Add(invitation);
        await _db.SaveChangesAsync(ct);
        var sent = false;
        var host = _config["InvitationSmtp:Host"];
        var from = _config["InvitationSmtp:From"];
        var frontend = _config["InvitationSmtp:FrontendUrl"];
        if (!string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(from) && Uri.TryCreate(frontend, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps)
        {
            try
            {
                using var client = new SmtpClient(host, _config.GetValue("InvitationSmtp:Port", 587)) { EnableSsl = true, Timeout = 10000 };
                var username = _config["InvitationSmtp:Username"];
                if (!string.IsNullOrWhiteSpace(username)) client.Credentials = new NetworkCredential(username, _config["InvitationSmtp:Password"]);
                using var message = new MailMessage(from, invitation.Email, "SalesFlow — komanda dəvəti", $"Dəvəti qəbul etmək üçün qeydiyyatdan keçin və ya hesabınıza daxil olun: {frontend!.TrimEnd('/')}/invite#{token}\nDəvət 7 gün etibarlıdır.");
                await client.SendMailAsync(message).WaitAsync(TimeSpan.FromSeconds(12), ct);
                sent = true;
            }
            catch (Exception e) when (e is SmtpException or ArgumentException or InvalidOperationException or TimeoutException) { /* Token is still available to copy manually. */ }
        }
        return StatusCode(201, new { invitation.Id, token, emailSent = sent });
    }

    [HttpPost("accept")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Accept(AcceptInvitationRequest req, CancellationToken ct)
    {
        if (req.Token is null || req.Token.Length != 64 || !req.Token.All(Uri.IsHexDigit)) throw new ValidationException("Invalid invitation token.");
        var tenantId = await _db.AcceptInvitationAsync(Hash(req.Token.ToUpperInvariant()), ct);
        return Ok(new { tenantId });
    }

    [HttpPatch("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        var a = await _guard.RequireAsync(ct, MemberRole.Owner, MemberRole.Admin);
        var item = await _db.TenantInvitations.SingleOrDefaultAsync(x => x.TenantId == a.TenantId && x.Id == id, ct) ?? throw new NotFoundException("Invitation not found.");
        if (a.Role == MemberRole.Admin && item.Role == MemberRole.Admin) throw new ForbiddenException("Role is not permitted.");
        item.Revoke();
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    public sealed record CreateInvitationRequest(string Email, MemberRole Role);
    public sealed record AcceptInvitationRequest(string Token);
}
