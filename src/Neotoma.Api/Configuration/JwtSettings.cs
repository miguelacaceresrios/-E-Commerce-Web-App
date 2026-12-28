namespace Neotoma.Api.Configuration;

/// <summary>
/// Configuration class for JWT (JSON Web Token) settings.
/// Reads JWT configuration values from environment variables.
/// </summary>
public class JwtSettings
{
    /// <summary>
    /// Gets or sets the secret key used to sign and verify JWT tokens.
    /// Retrieved from the JWT_SECRET_KEY environment variable.
    /// </summary>
    public string SecretKey { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the issuer of the JWT token.
    /// Retrieved from the JWT_ISSUER environment variable.
    /// </summary>
    public string Issuer { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the audience for which the JWT token is intended.
    /// Retrieved from the JWT_AUDIENCE environment variable.
    /// </summary>
    public string Audience { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the expiration time for JWT tokens in minutes.
    /// Retrieved from the JWT_EXPIRATION_MINUTES environment variable.
    /// </summary>
    public int ExpirationMinutes { get; set; }

    /// <summary>
    /// Loads the settings from environment variables and stops the application if any is missing or unsafe.
    /// </summary>
    public static JwtSettings FromEnvironment()
    {
        var settings = new JwtSettings
        {
            SecretKey = Required("JWT_SECRET_KEY"),
            Issuer = Required("JWT_ISSUER"),
            Audience = Required("JWT_AUDIENCE"),
            ExpirationMinutes = int.TryParse(Environment.GetEnvironmentVariable("JWT_EXPIRATION_MINUTES"), out var minutes) ? minutes : 60
        };

        // HMAC-SHA256 needs a key of at least 256 bits.
        if (System.Text.Encoding.UTF8.GetByteCount(settings.SecretKey) < 32)
            throw new InvalidOperationException("JWT_SECRET_KEY must have at least 32 bytes.");

        return settings;
    }

    private static string Required(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"The environment variable {name} is missing.");
}
