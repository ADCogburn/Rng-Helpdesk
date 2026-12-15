using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Api.Security;

namespace RngHelpdesk.Api.Tests.Controllers;

public class DinkRoutingControllerTests
{
    [Fact]
    public void RoutingAndTokenEndpoints_AreOwnerOnly()
    {
        var authorize = typeof(DinkRoutingController).GetCustomAttribute<AuthorizeAttribute>();

        Assert.Equal(AuthPolicies.OwnerOnly, authorize?.Policy);
        Assert.Empty(typeof(DinkRoutingController).GetMethods().SelectMany(m => m.GetCustomAttributes<AllowAnonymousAttribute>()));
    }

    [Fact]
    public void Ingest_IsAnonymousAndRateLimited()
    {
        var method = typeof(DinkIngestController).GetMethod(nameof(DinkIngestController.Ingest))!;

        Assert.NotNull(method.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(method.GetCustomAttribute<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>());
    }
}
