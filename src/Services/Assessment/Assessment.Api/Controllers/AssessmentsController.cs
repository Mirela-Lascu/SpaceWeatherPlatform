using System.ComponentModel.DataAnnotations;
using Assessment.Core;
using Microsoft.AspNetCore.Mvc;
using SpaceWeather.Contracts.Rest;

namespace Assessment.Api.Controllers;

/// <summary>The public endpoints described in contracts/openapi/assessment.yaml.</summary>
[ApiController]
[Route("api")]
public sealed class AssessmentsController(IAssessmentRepository repository, TimeProvider clock) : ControllerBase
{
    private const int DefaultHours = 24;
    private const int MaxHours = 168;

    [HttpGet("assessments/current")]
    public async Task<ActionResult<AssessmentResponse>> GetCurrent(CancellationToken cancellationToken)
    {
        var assessment = await repository.GetNewestAssessmentAsync(cancellationToken);
        return assessment is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No data was assessed yet.")
            : assessment.ToResponse();
    }

    [HttpGet("warnings")]
    public async Task<ListResponse<WarningResponse>> GetWarnings(
        [Range(1, MaxHours)] int hours = DefaultHours, CancellationToken cancellationToken = default)
    {
        var warnings = await repository.GetWarningsAsync(clock.GetUtcNow().AddHours(-hours), cancellationToken);
        return new([.. warnings.Select(warning => warning.ToResponse())]);
    }
}
