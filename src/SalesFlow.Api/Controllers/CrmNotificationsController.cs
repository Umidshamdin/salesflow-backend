using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Security;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;
using SalesFlow.Infrastructure.Persistence;

namespace SalesFlow.Api.Controllers;

[ApiController, Authorize, Route("api/crm-notifications")]
public sealed class CrmNotificationsController : ControllerBase
{
    private readonly AccessGuard _guard;
    private readonly SalesFlowDbContext _db;
    public CrmNotificationsController(AccessGuard guard, SalesFlowDbContext db) => (_guard, _db) = (guard, db);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var a = await _guard.RequireAsync(ct);
        return Ok(await Alerts(a, ct));
    }
    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken ct)
    {
        var a = await _guard.RequireAsync(ct);
        return Ok(await _db.NotificationReceipts.AsNoTracking().Where(x => x.TenantId == a.TenantId && x.MemberId == a.MemberId).OrderByDescending(x => x.ReadAt).Take(100).Select(x => new { x.Id, x.AlertKey, x.Title, x.Count, x.ReadAt }).ToListAsync(ct));
    }
    [HttpPost("read/{key}")]
    public async Task<IActionResult> Read(string key, CancellationToken ct)
    {
        var a = await _guard.RequireAsync(ct);
        var item = (await Alerts(a, ct)).FirstOrDefault(x => x.Id == key) ?? throw new NotFoundException("Alert no longer exists.");
        _db.NotificationReceipts.Add(new NotificationReceipt(a.TenantId, a.MemberId, item.Id, item.Title, item.Count));
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
    private async Task<AlertDto[]> Alerts(AccessContext a, CancellationToken ct)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var tasks = await _db.SalesTasks.CountAsync(x => x.TenantId == a.TenantId && x.Status == SalesTaskStatus.Open && x.DueAt != null && x.DueAt < now && (a.Role != MemberRole.Sales || x.AssignedMemberId == a.MemberId), ct);
        var invoices = await _db.SalesInvoices.CountAsync(x => x.TenantId == a.TenantId && x.Status == InvoiceStatus.Issued && x.DueDate < today && x.PaidAmount < x.TotalAmount, ct);
        var low = await _db.Products.CountAsync(x => x.TenantId == a.TenantId && x.IsActive && x.TrackInventory && x.StockQuantity > 0 && x.StockQuantity <= x.MinimumStock, ct);
        var empty = await _db.Products.CountAsync(x => x.TenantId == a.TenantId && x.IsActive && x.TrackInventory && x.StockQuantity == 0, ct);
        return new[] { new AlertDto("overdue-tasks", "Gecikmiş tapşırıqlar", tasks, "/tasks"), new AlertDto("overdue-invoices", "Gecikmiş hesab-fakturalar", invoices, "/invoices"), new AlertDto("low-stock", "Azalan ehtiyat", low, "/products/inventory"), new AlertDto("out-of-stock", "Stokda olmayan məhsullar", empty, "/products/inventory") }.Where(x => x.Count > 0).ToArray();
    }
    public sealed record AlertDto(string Id, string Title, int Count, string Href);
}
