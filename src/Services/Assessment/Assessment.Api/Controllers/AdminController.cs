using System.ComponentModel.DataAnnotations;
using Assessment.Api.Security;
using Assessment.Core;
using Microsoft.AspNetCore.Mvc;
using SpaceWeather.Contracts.Rest;
using SpaceWeather.Messaging;

namespace Assessment.Api.Controllers;

/// <summary>The endpoints that need the admin key, described in contracts/openapi/assessment.yaml.</summary>
[ApiController]
[Route("api/admin")]
[ServiceFilter<AdminKeyFilter>]
public sealed class AdminController : ControllerBase
{
    [HttpPost("drills")]
    public async Task<ActionResult<WarningResponse>> StartDrill(
        DrillRequest request, [FromServices] DrillService drills, CancellationToken cancellationToken)
    {
        var warning = await drills.StartAsync(
            request.Kp, TimeSpan.FromMinutes(request.ValidMinutes), cancellationToken);
        return warning is null
            ? Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Skipped: a drill of the same or a higher level is still valid.")
            : StatusCode(StatusCodes.Status201Created, warning.ToResponse());
    }

    [HttpPost("assessment/dead-letters/replay")]
    public async Task<ReplayResponse> ReplayDeadLetters(
        [FromServices] DeadLetterReplayer replayer, CancellationToken cancellationToken) =>
        new(await replayer.ReplayAsync(cancellationToken));
}

public sealed record DrillRequest(
    [Range(GeomagneticScale.StormKp, GeomagneticScale.MaxKp)] double Kp,
    [Range(1, 180)] int ValidMinutes = 15);
