using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalesFlow.Api.Documents;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Security;
using SalesFlow.Infrastructure.Persistence;

namespace SalesFlow.Api.Controllers;

[ApiController, Authorize, Route("api/documents")]
public sealed class CommercialDocumentsController : ControllerBase
{
    private readonly SalesFlowDbContext _db;
    private readonly AccessGuard _guard;
    public CommercialDocumentsController(SalesFlowDbContext db, AccessGuard guard) => (_db,_guard) = (db,guard);
    [HttpGet("quotes/{id:guid}")]
    public async Task<IActionResult> Quote(Guid id, CancellationToken ct)
    {
        var access = await _guard.RequireAsync(ct);
        var q = await _db.SalesQuotes.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == access.TenantId && x.Id == id,ct) ?? throw new NotFoundException("Quote not found.");
        var lines = await Lines(access.TenantId,q.Id,ct);
        var parties = await Parties(access.TenantId,q.CustomerId,ct);
        var bytes = CommercialPdf.Render("Qiymət təklifi",q.Number,parties.Issuer,parties.Customer,q.Currency,q.ValidUntil.ToString("dd.MM.yyyy"),q.Status.ToString(),lines,new DocumentTotal[] { new("ƏDV-siz məbləğ",q.NetAmount), new("ƏDV",q.TaxAmount), new("Yekun məbləğ",q.TotalAmount) });
        return File(bytes,"application/pdf",$"quote-{q.Id:N}.pdf");
    }
    [HttpGet("invoices/{id:guid}")]
    public async Task<IActionResult> Invoice(Guid id, CancellationToken ct)
    {
        var access = await _guard.RequireAsync(ct);
        var invoice = await _db.SalesInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == access.TenantId && x.Id == id,ct) ?? throw new NotFoundException("Invoice not found.");
        var order = await _db.SalesOrders.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == access.TenantId && x.Id == invoice.OrderId,ct) ?? throw new NotFoundException("Order not found.");
        var lines = await Lines(access.TenantId,order.QuoteId,ct);
        var parties = await Parties(access.TenantId,invoice.CustomerId,ct);
        var bytes = CommercialPdf.Render("Hesab-faktura",invoice.Number,parties.Issuer,parties.Customer,invoice.Currency,invoice.DueDate.ToString("dd.MM.yyyy"),invoice.Status.ToString(),lines,new DocumentTotal[] {new("Yekun məbləğ",invoice.TotalAmount),new("Ödənilib",invoice.PaidAmount),new("Qalıq",invoice.OutstandingAmount)});
        return File(bytes,"application/pdf",$"invoice-{invoice.Id:N}.pdf");
    }
    private async Task<DocumentLine[]> Lines(Guid tenantId,Guid quoteId,CancellationToken ct)
    {
        var items=await _db.SalesQuoteLines.AsNoTracking().Where(x=>x.TenantId==tenantId&&x.QuoteId==quoteId).OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id).Take(5001).Select(x=>new DocumentLine(x.Description,x.Sku,x.Quantity,x.UnitPrice,x.TaxAmount,x.NetAmount+x.TaxAmount)).ToArrayAsync(ct);
        if(items.Length>5000) throw new ValidationException("The document exceeds the export line limit.");
        return items;
    }
    private async Task<(string Issuer,string Customer)> Parties(Guid tenantId,Guid customerId,CancellationToken ct)
    {
        var issuer=await _db.Organizations.AsNoTracking().Where(x=>x.TenantId==tenantId).Select(x=>x.LegalName).SingleOrDefaultAsync(ct);
        var customer=await _db.Customers.AsNoTracking().Where(x=>x.TenantId==tenantId&&x.Id==customerId).Select(x=>x.Name).SingleOrDefaultAsync(ct);
        return (issuer??"—",customer??"—");
    }
}
