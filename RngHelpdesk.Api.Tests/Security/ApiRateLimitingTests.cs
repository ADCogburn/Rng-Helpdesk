using Microsoft.AspNetCore.Http;
using RngHelpdesk.Api.Security;

namespace RngHelpdesk.Api.Tests.Security;

public class ApiRateLimitingTests
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    [InlineData("/build-id")]
    [InlineData("/discord/interactions")]
    public void ProbeAndDiscordPaths_AreExempt(string path)
    {
        Assert.True(ApiRateLimiting.IsExempt(path));
    }

    [Theory]
    [InlineData("/auth/login")]
    [InlineData("/public/overview")]
    [InlineData("/dink/ingest/token")]
    [InlineData("/export/monthly")]
    public void OrdinaryApiPaths_AreNotExempt(string path)
    {
        Assert.False(ApiRateLimiting.IsExempt(path));
    }

    [Fact]
    public void ClientKey_UsesRemoteIp_OrUnknown()
    {
        var withIp = new DefaultHttpContext();
        withIp.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("203.0.113.9");
        Assert.Equal("203.0.113.9", ApiRateLimiting.ClientKey(withIp));

        Assert.Equal("unknown", ApiRateLimiting.ClientKey(new DefaultHttpContext()));
    }
}
