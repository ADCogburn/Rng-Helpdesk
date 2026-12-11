using System.Text;
using Microsoft.IdentityModel.Tokens;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Api.Startup;

/// <summary>
/// Reads and checks the configuration Program.cs needs before it builds the app. Outside
/// Development, missing or placeholder secrets fail startup instead of surfacing later as a
/// confusing Npgsql or signing error.
/// </summary>
public static class StartupConfiguration
{
    public const string JwtKeyKey = "Jwt:Key";
    public const string ConnectionStringKey = "ConnectionStrings:RngHelpdeskDB";

    /// <summary>HMAC-SHA256 needs a key of at least 256 bits.</summary>
    public const int MinimumJwtKeyBytes = 32;

    public const string OwnerDiscordIdKey = "Bootstrap:OwnerDiscordId";
    public const string OwnerUsernameKey = "Bootstrap:OwnerUsername";
    public const string OwnerPasswordKey = "Bootstrap:OwnerPassword";

    // The committed fallbacks in appsettings.json. Development overrides them via user-secrets.
    private const string JwtKeyPlaceholderPrefix = "TODO";
    private const string PlaceholderConnectionString = "Host=localhost;Database=rnghelpdesk;Username=postgres;Password=;";

    public static void Validate(IConfiguration config, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
            return;

        var errors = new List<string>();

        var jwtKey = config[JwtKeyKey];
        if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.StartsWith(JwtKeyPlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
            errors.Add($"'{JwtKeyKey}' is missing or still the committed placeholder.");
        else if (Encoding.UTF8.GetByteCount(jwtKey) < MinimumJwtKeyBytes)
            errors.Add($"'{JwtKeyKey}' must be at least {MinimumJwtKeyBytes} bytes.");

        var connectionString = config[ConnectionStringKey];
        if (string.IsNullOrWhiteSpace(connectionString) || connectionString.Trim() == PlaceholderConnectionString)
            errors.Add($"'{ConnectionStringKey}' is missing or still the committed placeholder.");

        if (errors.Count > 0)
            throw new InvalidOperationException(
                $"Refusing to start in '{environment.EnvironmentName}': {string.Join(" ", errors)}");
    }

    public static TokenValidationParameters JwtValidationParameters(IConfiguration config, IHostEnvironment environment) => new()
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        // Development skips expiry so long-lived local sessions keep working.
        ValidateLifetime = !environment.IsDevelopment(),
        ValidateIssuerSigningKey = true,

        ValidIssuer = config["Jwt:Issuer"],
        ValidAudience = config["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config[JwtKeyKey]!))
    };

    /// <summary>
    /// Returns null when no first-Owner bootstrap is configured. All three keys must be set
    /// together; a partial or malformed setup throws rather than silently skipping.
    /// </summary>
    public static OwnerBootstrapSettings? OwnerBootstrap(IConfiguration config)
    {
        var discordId = config[OwnerDiscordIdKey];
        var username = config[OwnerUsernameKey];
        var password = config[OwnerPasswordKey];

        var keys = new[] { (OwnerDiscordIdKey, discordId), (OwnerUsernameKey, username), (OwnerPasswordKey, password) };
        var missing = keys.Where(k => string.IsNullOrWhiteSpace(k.Item2)).Select(k => k.Item1).ToList();

        if (missing.Count == keys.Length)
            return null;

        if (missing.Count > 0)
            throw new InvalidOperationException(
                $"Owner bootstrap is partially configured; also set: {string.Join(", ", missing)}.");

        if (!ulong.TryParse(discordId, out var parsedId) || parsedId == 0)
            throw new InvalidOperationException($"'{OwnerDiscordIdKey}' must be a Discord snowflake id.");

        return new OwnerBootstrapSettings(parsedId, username!, password!);
    }
}
