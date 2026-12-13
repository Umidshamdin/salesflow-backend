using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalesFlow.Application.Features.Enterprise;

namespace SalesFlow.Api.Controllers;

[ApiController, Authorize, Route("api/sales-dashboard/analytics")]
public sealed class EnterpriseDashboardAnalyticsController : ControllerBase
{
    private readonly EnterpriseDashboardService _service;

    public EnterpriseDashboardAnalyticsController(EnterpriseDashboardService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) => Ok(await _service.Get(ct, from, to));
}