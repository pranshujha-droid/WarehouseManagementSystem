using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaWms.Infrastructure.Integrations.Neon;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class NeonController(INeonIntegrationService neon) : ControllerBase
{
    [HttpGet("status")]
    [AllowAnonymous]
    public async Task<ActionResult<NeonStatusResponse>> GetStatus(CancellationToken ct)
        => Ok(await neon.GetStatusAsync(ct));

    [HttpPost("realtime/seal")]
    [Authorize]
    public ActionResult<SealedQueryResponse> SealLiveQuery([FromQuery] string queryKey = "batches")
        => Ok(neon.SealLiveQuery(queryKey));
}
