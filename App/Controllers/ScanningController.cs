using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Application.Services.Scanning;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ScanningController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IScanningService _scanningService;

    public ScanningController(
        IAppDbContext db,
        ICurrentUserService currentUser,
        IScanningService scanningService)
    {
        _db = db;
        _currentUser = currentUser;
        _scanningService = scanningService;
    }

    [HttpGet("history")]
    public async Task<ActionResult<object>> GetHistory([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var events = await _db.ScanEvents
            .AsNoTracking()
            .OrderByDescending(e => e.ScannedAtUtc)
            .Take(Math.Clamp(take, 1, 200))
            .Select(e => new
            {
                e.Id,
                ScanType = e.ScanType.ToString(),
                Action = e.Action.ToString(),
                e.RawCode,
                ResolvedEntityType = e.ResolvedEntityType.ToString(),
                e.ResolvedEntityId,
                e.ResolvedLabel,
                e.ReaderDeviceId,
                e.ScannedBy,
                e.ScannedAtUtc,
                e.IsSuccess,
                e.Notes
            })
            .ToListAsync(ct);

        return Ok(events);
    }

    [HttpPost("scan")]
    public async Task<ActionResult<object>> Scan([FromBody] ScanRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code))
            return BadRequest(new { message = "Scan code is required." });

        if (req.Action is ScanAction.Putaway or ScanAction.CycleCount &&
            !User.IsInRole("WarehouseOperator") && !User.IsInRole("WarehouseManager") && !User.IsInRole("Admin"))
        {
            return Forbid();
        }

        var result = await _scanningService.ProcessScanAsync(req, _currentUser.Username, ct);
        if (!result.Matched)
            return NotFound(new { Matched = false, message = $"No batch, bin, or material matched '{req.Code.Trim()}'." });

        return Ok(new
        {
            result.Matched,
            EntityType = result.EntityType.ToString(),
            result.ActionResult,
            Data = result.Payload
        });
    }

    [HttpPost("rfid-bulk")]
    public async Task<ActionResult<object>> RfidBulkRead([FromBody] RfidBulkScanRequest req, CancellationToken ct)
    {
        var result = await _scanningService.ProcessRfidBulkAsync(req, _currentUser.Username, ct);
        return Ok(result);
    }
}
