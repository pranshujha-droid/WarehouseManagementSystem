using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "QaOfficer,QcAnalyst,WarehouseManager,Admin")]
public sealed class AuditLogsController : ControllerBase
{
    private readonly IAppDbContext _db;

    public AuditLogsController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<object>> GetAuditLogs([FromQuery] int take = 100, CancellationToken ct = default)
    {
        var logs = await _db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(Math.Clamp(take, 1, 500))
            .Select(a => new
            {
                a.Id,
                a.TimestampUtc,
                a.Username,
                Action = a.Action.ToString(),
                a.EntityName,
                a.EntityId,
                a.Reason,
                a.OldValuesJson,
                a.NewValuesJson
            })
            .ToListAsync(ct);

        return Ok(logs);
    }

    [HttpGet("esignatures")]
    public async Task<ActionResult<object>> GetESignatures(CancellationToken ct)
    {
        var records = await _db.ESignatures
            .AsNoTracking()
            .OrderByDescending(e => e.SignedAtUtc)
            .Take(100)
            .ToListAsync(ct);

        return Ok(records);
    }
}
