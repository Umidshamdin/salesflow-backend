using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalesFlow.Application.Common.Pagination;
using SalesFlow.Application.Features.Inventory;

namespace SalesFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/inventory")]
public sealed class InventoryController : ControllerBase
{
    private readonly InventoryService _service;

    public InventoryController(InventoryService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null, [FromQuery] string? status = null, [FromQuery] bool? active = null, CancellationToken ct = default)
        => Ok(await _service.ListAsync(new PageRequest(page, pageSize), search, status, active, ct));

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken ct)
        => Ok(await _service.SummaryAsync(ct));

    [HttpGet("{productId:guid}")]
    public async Task<IActionResult> Get(Guid productId, CancellationToken ct)
        => Ok(await _service.GetAsync(productId, ct));

    [HttpPost("{productId:guid}/enable")]
    public async Task<IActionResult> Enable(Guid productId, EnableInventoryRequest request, CancellationToken ct)
        => Ok(await _service.EnableAsync(productId, request, ct));

    [HttpPut("{productId:guid}/minimum-stock")]
    public async Task<IActionResult> UpdateMinimum(Guid productId, UpdateMinimumStockRequest request, CancellationToken ct)
        => Ok(await _service.UpdateMinimumAsync(productId, request, ct));

    [HttpPost("{productId:guid}/movements")]
    public async Task<IActionResult> Move(Guid productId, StockMovementRequest request, CancellationToken ct)
        => Ok(await _service.MoveAsync(productId, request, ct));

    [HttpGet("{productId:guid}/movements")]
    public async Task<IActionResult> History(Guid productId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _service.HistoryAsync(productId, new PageRequest(page, pageSize), ct));
}