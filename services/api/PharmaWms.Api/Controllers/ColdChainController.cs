using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Api.Hubs;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ColdChainController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly IHubContext<WarehouseHub> _hub;

    public ColdChainController(IAppDbContext db, IHubContext<WarehouseHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    [HttpGet("logs")]
    public async Task<ActionResult<object>> GetLogs(CancellationToken ct)
    {
        var logs = await _db.TemperatureLogs
            .Include(t => t.Zone)
            .AsNoTracking()
            .OrderByDescending(t => t.RecordedAtUtc)
            .Take(50)
            .Select(t => new
            {
                t.Id,
                ZoneCode = t.Zone.Code,
                ZoneName = t.Zone.Name,
                t.SensorId,
                t.TemperatureCelsius,
                t.HumidityPercent,
                t.IsExcursion,
                t.RecordedAtUtc
            })
            .ToListAsync(ct);

        return Ok(logs);
    }

    [HttpGet("alerts")]
    public async Task<ActionResult<object>> GetAlerts(CancellationToken ct)
    {
        var alerts = await _db.ExcursionAlerts
            .Include(a => a.Zone)
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(50)
            .Select(a => new
            {
                a.Id,
                ZoneCode = a.Zone.Code,
                ZoneName = a.Zone.Name,
                Severity = a.Severity.ToString(),
                a.RecordedTempCelsius,
                a.AllowedRange,
                a.Status,
                a.AiTriageSummary,
                a.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(alerts);
    }

    [HttpPost("readings")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,QaOfficer,Admin")]
    public async Task<ActionResult<object>> RecordReading([FromBody] RecordTemperatureRequest req, CancellationToken ct)
    {
        var zone = await _db.StorageZones.FirstOrDefaultAsync(z => z.Id == req.ZoneId, ct)
            ?? throw new NotFoundDomainException(nameof(StorageZone), req.ZoneId);

        var isExcursion = req.TemperatureCelsius < zone.MinTempCelsius || req.TemperatureCelsius > zone.MaxTempCelsius;

        var log = new TemperatureLog
        {
            ZoneId = zone.Id,
            SensorId = req.SensorId.Trim(),
            TemperatureCelsius = req.TemperatureCelsius,
            HumidityPercent = req.HumidityPercent,
            IsExcursion = isExcursion,
            RecordedAtUtc = DateTime.UtcNow
        };
        _db.TemperatureLogs.Add(log);

        ExcursionAlert? alert = null;
        if (isExcursion)
        {
            var delta = Math.Max(
                Math.Max(0, zone.MinTempCelsius - req.TemperatureCelsius),
                Math.Max(0, req.TemperatureCelsius - zone.MaxTempCelsius));

            alert = new ExcursionAlert
            {
                ZoneId = zone.Id,
                TemperatureLogId = log.Id,
                Severity = delta >= 3m ? ExcursionSeverity.Critical : ExcursionSeverity.Warning,
                RecordedTempCelsius = req.TemperatureCelsius,
                AllowedRange = $"{zone.MinTempCelsius}°C – {zone.MaxTempCelsius}°C",
                Status = "Open"
            };
            _db.ExcursionAlerts.Add(alert);
        }

        await _db.SaveChangesAsync(ct);

        if (alert is not null)
        {
            await _hub.Clients.All.SendAsync("ExcursionAlertRaised", new
            {
                alert.Id,
                zone.Code,
                zone.Name,
                alert.RecordedTempCelsius,
                alert.AllowedRange,
                Severity = alert.Severity.ToString()
            }, ct);
        }

        return Ok(new
        {
            log.Id,
            log.IsExcursion,
            AlertId = alert?.Id
        });
    }
}
