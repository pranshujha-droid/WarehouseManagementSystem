using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaWms.Application.DTOs;
using PharmaWms.Application.Services.Operations;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/operations")]
[Authorize]
public sealed class WarehouseOperationsController(IWarehouseOperationsService ops) : ControllerBase
{
    [HttpPost("allocate")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> AllocateWithRules([FromBody] AllocateWithRulesRequest req, CancellationToken ct)
        => Ok(await ops.AllocateWithRulesAsync(req, ct));

    [HttpGet("waves")]
    public async Task<ActionResult<object>> GetWaves(CancellationToken ct)
        => Ok(await ops.GetWavesAsync(ct));

    [HttpPost("waves")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CreateWave([FromBody] CreateWaveRequest req, CancellationToken ct)
        => Ok(await ops.CreateWaveAsync(req, ct));

    [HttpPost("waves/{id:guid}/release")]
    [Authorize(Roles = "WarehouseManager,Admin")]
    public async Task<ActionResult<object>> ReleaseWave(Guid id, CancellationToken ct)
        => Ok(await ops.ReleaseWaveAsync(id, ct));

    [HttpGet("replenishments")]
    public async Task<ActionResult<object>> GetReplenishments(CancellationToken ct)
        => Ok(await ops.GetReplenishmentsAsync(ct));

    [HttpPost("replenishments")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CreateReplenishment([FromBody] CreateReplenishmentRequest req, CancellationToken ct)
        => Ok(await ops.CreateReplenishmentAsync(req, ct));

    [HttpPost("replenishments/{id:guid}/complete")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CompleteReplenishment(Guid id, CancellationToken ct)
        => Ok(await ops.CompleteReplenishmentAsync(id, ct));

    [HttpGet("trace/{batchLotId:guid}")]
    public async Task<ActionResult<object>> TraceBatch(Guid batchLotId, CancellationToken ct)
        => Ok(await ops.TraceBatchGenealogyAsync(batchLotId, ct));

    [HttpGet("uom-breakdown")]
    public ActionResult<UomBreakdown> BreakdownUom(
        [FromQuery] decimal totalUnits,
        [FromQuery] decimal unitsPerCase = 24,
        [FromQuery] decimal unitsPerInnerPack = 6)
        => Ok(ops.BreakdownUom(totalUnits, unitsPerCase, unitsPerInnerPack));

    [HttpGet("3pl/clients")]
    public async Task<ActionResult<object>> GetClients(CancellationToken ct)
        => Ok(await ops.GetClientsAsync(ct));

    [HttpPost("3pl/clients")]
    [Authorize(Roles = "WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CreateClient([FromBody] CreateClientTenantRequest req, CancellationToken ct)
        => Ok(await ops.CreateClientAsync(req, ct));

    [HttpPost("3pl/charges")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> RecordCharge([FromBody] RecordClientChargeRequest req, CancellationToken ct)
        => Ok(await ops.RecordClientChargeAsync(req, ct));

    [HttpGet("channels")]
    public async Task<ActionResult<object>> GetChannels(CancellationToken ct)
        => Ok(await ops.GetChannelReservationsAsync(ct));

    [HttpPost("channels")]
    [Authorize(Roles = "WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CreateChannelReservation([FromBody] CreateChannelReservationRequest req, CancellationToken ct)
        => Ok(await ops.CreateChannelReservationAsync(req, ct));

    [HttpPost("returns/{returnOrderId:guid}/grade")]
    [Authorize(Roles = "WarehouseOperator,QaOfficer,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> GradeReturn(Guid returnOrderId, [FromBody] GradeReturnRequest req, CancellationToken ct)
        => Ok(await ops.GradeReturnAsync(returnOrderId, req, ct));
}
