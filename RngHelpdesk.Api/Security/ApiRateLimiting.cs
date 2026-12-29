using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using RngHelpdesk.Api.Controllers;

namespace RngHelpdesk.Api.Security;

/// <summary>
/// Per-IP (and, for guide item search, per-member) limits. The Worker applies a coarser
/// edge limit in production; these still apply locally and as a second line behind it.
/// <c>/health</c> and <c>/build-id</c> are exempt so the Worker's container probes are never 429.
/// Discord interactions are exempt: the signature is the credential, and Discord's IPs are shared.
/// </summary>
public static class ApiRateLimiting
{
    public const string LoginPolicy = "login";
    public const string PublicPolicy = "public";
    public const string ExportPolicy = "export";

    public const int LoginPermitLimit = 10;
    public const int PublicPermitLimit = 120;
    public const int ExportPermitLimit = 20;
    public const int GlobalPermitLimit = 300;
    public const int DinkIngestPermitLimit = 120;
    public const int GuideItemSearchPermitLimit = 30;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static string ClientKey(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    public static bool IsExempt(PathString path) =>
        path.StartsWithSegments("/health")
        || path.StartsWithSegments("/build-id")
        || path.StartsWithSegments("/discord/interactions");

    public static void AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsync(
                    "Too many requests. Try again in a minute.",
                    cancellationToken);
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                if (IsExempt(httpContext.Request.Path))
                    return RateLimitPartition.GetNoLimiter("exempt");

                return RateLimitPartition.GetFixedWindowLimiter(
                    ClientKey(httpContext),
                    _ => WindowOptions(GlobalPermitLimit));
            });

            options.AddPolicy(LoginPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientKey(httpContext),
                    _ => WindowOptions(LoginPermitLimit)));

            options.AddPolicy(PublicPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientKey(httpContext),
                    _ => WindowOptions(PublicPermitLimit)));

            options.AddPolicy(ExportPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientKey(httpContext),
                    _ => WindowOptions(ExportPermitLimit)));

            // Per-IP limit on the anonymous Dink ingest endpoint (the per-RSN limit is in the handler).
            // ASPNETCORE_FORWARDEDHEADERS_ENABLED makes RemoteIpAddress the real client behind the Worker.
            options.AddPolicy(DinkIngestController.RateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientKey(httpContext),
                    _ => WindowOptions(DinkIngestPermitLimit)));

            // Guide editor item search: per signed-in member (falls back to IP).
            options.AddPolicy(GuidesController.ItemSearchRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.User.Identity?.IsAuthenticated == true
                        ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "member"
                        : ClientKey(httpContext),
                    _ => WindowOptions(GuideItemSearchPermitLimit)));
        });
    }

    private static FixedWindowRateLimiterOptions WindowOptions(int permitLimit) => new()
    {
        PermitLimit = permitLimit,
        Window = Window
    };
}
