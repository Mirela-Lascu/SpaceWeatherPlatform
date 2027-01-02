using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Assessment.Api.Security;

/// <summary>Refuses requests without the right X-Admin-Key header. It runs before the request body is read.</summary>
internal sealed class AdminKeyFilter(IOptions<AdminOptions> options) : IAuthorizationFilter
{
    private const string Header = "X-Admin-Key";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!IsRight(context.HttpContext.Request.Headers[Header].ToString()))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = $"The header {Header} is missing or wrong.",
            })
            {
                StatusCode = StatusCodes.Status401Unauthorized,
            };
        }
    }

    // The comparison always takes the same time, so the time says nothing about how much of a guess is right.
    private bool IsRight(string key) =>
        CryptographicOperations.FixedTimeEquals(Hash(key), Hash(options.Value.Key));

    private static byte[] Hash(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
}
