using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using RngHelpdesk.Api.Startup;

namespace RngHelpdesk.Api.Tests.Startup;

public class StartupConfigurationTests
{
    private const string ValidKey = "a-real-signing-key-that-is-at-least-32-bytes";
    private const string ValidConnectionString = "Host=db;Database=rnghelpdesk;Username=app;Password=secret";

    private static IHostEnvironment Environment(string name) => new HostingEnvironment { EnvironmentName = name };

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(v => v.Key, v => v.Value))
            .Build();

    private static IConfiguration ValidConfig() => Config(
        ("Jwt:Key", ValidKey),
        ("ConnectionStrings:RngHelpdeskDB", ValidConnectionString));

    // -- Required secrets --

    [Fact]
    public void Validate_ProductionWithRealSecrets_DoesNotThrow()
    {
        StartupConfiguration.Validate(ValidConfig(), Environment(Environments.Production));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("TODO: Get from local secrets")]
    [InlineData("too-short-key")]
    public void Validate_ProductionWithMissingPlaceholderOrShortJwtKey_ThrowsNamingJwtKey(string? key)
    {
        var config = Config(("Jwt:Key", key), ("ConnectionStrings:RngHelpdeskDB", ValidConnectionString));

        var ex = Assert.Throws<InvalidOperationException>(
            () => StartupConfiguration.Validate(config, Environment(Environments.Production)));

        Assert.Contains("Jwt:Key", ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("Host=localhost;Database=rnghelpdesk;Username=postgres;Password=;")]
    public void Validate_ProductionWithMissingOrPlaceholderConnectionString_ThrowsNamingConnectionString(string? connectionString)
    {
        var config = Config(("Jwt:Key", ValidKey), ("ConnectionStrings:RngHelpdeskDB", connectionString));

        var ex = Assert.Throws<InvalidOperationException>(
            () => StartupConfiguration.Validate(config, Environment(Environments.Staging)));

        Assert.Contains("ConnectionStrings:RngHelpdeskDB", ex.Message);
    }

    [Fact]
    public void Validate_ProductionWithBothSecretsMissing_ReportsBoth()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => StartupConfiguration.Validate(Config(), Environment(Environments.Production)));

        Assert.Contains("Jwt:Key", ex.Message);
        Assert.Contains("ConnectionStrings:RngHelpdeskDB", ex.Message);
    }

    [Fact]
    public void Validate_DevelopmentWithPlaceholders_DoesNotThrow()
    {
        var config = Config(
            ("Jwt:Key", "TODO: Get from local secrets"),
            ("ConnectionStrings:RngHelpdeskDB", "Host=localhost;Database=rnghelpdesk;Username=postgres;Password=;"));

        StartupConfiguration.Validate(config, Environment(Environments.Development));
    }

    // -- JWT lifetime --

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Staging", true)]
    [InlineData("Production", true)]
    public void JwtValidationParameters_ValidateLifetimeOnlyOutsideDevelopment(string environment, bool expected)
    {
        var parameters = StartupConfiguration.JwtValidationParameters(ValidConfig(), Environment(environment));

        Assert.Equal(expected, parameters.ValidateLifetime);
    }

    // -- Owner bootstrap --

    [Fact]
    public void OwnerBootstrap_NoneConfigured_ReturnsNull()
    {
        Assert.Null(StartupConfiguration.OwnerBootstrap(Config()));
    }

    [Fact]
    public void OwnerBootstrap_AllConfigured_ReturnsSettings()
    {
        var settings = StartupConfiguration.OwnerBootstrap(Config(
            ("Bootstrap:OwnerDiscordId", "223456789012345678"),
            ("Bootstrap:OwnerUsername", "owner"),
            ("Bootstrap:OwnerPassword", "initial-owner-password")));

        Assert.NotNull(settings);
        Assert.Equal(223456789012345678UL, settings.DiscordId);
        Assert.Equal("owner", settings.Username);
        Assert.Equal("initial-owner-password", settings.Password);
    }

    [Fact]
    public void OwnerBootstrap_PartiallyConfigured_ThrowsWithoutLeakingPassword()
    {
        var config = Config(
            ("Bootstrap:OwnerUsername", "owner"),
            ("Bootstrap:OwnerPassword", "initial-owner-password"));

        var ex = Assert.Throws<InvalidOperationException>(() => StartupConfiguration.OwnerBootstrap(config));

        Assert.Contains("Bootstrap:OwnerDiscordId", ex.Message);
        Assert.DoesNotContain("initial-owner-password", ex.Message);
    }

    [Theory]
    [InlineData("not-a-number")]
    [InlineData("0")]
    public void OwnerBootstrap_InvalidDiscordId_Throws(string discordId)
    {
        var config = Config(
            ("Bootstrap:OwnerDiscordId", discordId),
            ("Bootstrap:OwnerUsername", "owner"),
            ("Bootstrap:OwnerPassword", "initial-owner-password"));

        var ex = Assert.Throws<InvalidOperationException>(() => StartupConfiguration.OwnerBootstrap(config));

        Assert.Contains("Bootstrap:OwnerDiscordId", ex.Message);
    }
}
