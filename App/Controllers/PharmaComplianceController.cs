using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Application.Services.Compliance;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/pharma-compliance")]
[Authorize]
public sealed class PharmaComplianceController(
    IPharmaComplianceService compliance,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpPost("serials/aggregate")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> AggregateSerials([FromBody] AggregateSerialsRequest req, CancellationToken ct)
        => Ok(await compliance.AggregateSerialsAsync(req, ct));

    [HttpGet("serials/{sgtin}")]
    public async Task<ActionResult<object>> GetSerialHierarchy(string sgtin, CancellationToken ct)
        => Ok(await compliance.GetSerialHierarchyAsync(sgtin, ct));

    [HttpPost("serials/{sgtin}/verify-decommission")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> VerifyOrDecommission(
        string sgtin,
        [FromBody] VerifyDecommissionSerialRequest req,
        CancellationToken ct)
        => Ok(await compliance.VerifyOrDecommissionSerialAsync(sgtin, req, ct));

    [HttpPost("vaccines/{batchLotId:guid}/tor")]
    [Authorize(Roles = "WarehouseOperator,QcAnalyst,QaOfficer,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> RecordTor(Guid batchLotId, [FromBody] RecordTorRequest req, CancellationToken ct)
        => Ok(await compliance.RecordTorExposureAsync(batchLotId, req, currentUser.Username, ct));

    [HttpGet("recalls")]
    public async Task<ActionResult<object>> GetRecalls(CancellationToken ct)
        => Ok(await compliance.GetRecallsAsync(ct));

    [HttpPost("recalls")]
    [Authorize(Roles = "QaOfficer,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> ExecuteRecall([FromBody] ExecuteRecallRequest req, CancellationToken ct)
        => Ok(await compliance.ExecuteBatchRecallAsync(req, currentUser.Username, ct));

    [HttpGet("controlled-substances")]
    public async Task<ActionResult<object>> GetControlledLogs(CancellationToken ct)
        => Ok(await compliance.GetControlledLogsAsync(ct));

    [HttpPost("controlled-substances/dual-custody")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> RecordDualCustody([FromBody] DualCustodyMovementRequest req, CancellationToken ct)
        => Ok(await compliance.RecordDualCustodyAsync(req, currentUser.Username, ct));

    [HttpGet("vaccine-kits")]
    public async Task<ActionResult<object>> GetVaccineKits(CancellationToken ct)
        => Ok(await compliance.GetVaccineKitsAsync(ct));

    [HttpPost("vaccine-kits")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> AssembleVaccineKit([FromBody] AssembleVaccineKitRequest req, CancellationToken ct)
        => Ok(await compliance.AssembleVaccineKitAsync(req, currentUser.Username, ct));

    [HttpPost("expiry-sweep")]
    [Authorize(Roles = "QaOfficer,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> RunExpirySweep(CancellationToken ct)
        => Ok(await compliance.RunExpiryAndRetestSweepAsync(ct));

    [HttpGet("capas")]
    public async Task<ActionResult<object>> GetCapas(CancellationToken ct)
        => Ok(await compliance.GetCapasAsync(ct));

    [HttpPost("capas")]
    [Authorize(Roles = "QcAnalyst,QaOfficer,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CreateCapa([FromBody] CreateCapaRequest req, CancellationToken ct)
        => Ok(await compliance.CreateCapaAsync(req, ct));

    [HttpPost("capas/{id:guid}/close")]
    [Authorize(Roles = "QaOfficer,Admin")]
    public async Task<ActionResult<object>> CloseCapa(Guid id, [FromBody] CloseCapaRequest req, CancellationToken ct)
        => Ok(await compliance.CloseCapaAsync(id, req, currentUser.Username, ct));
}
