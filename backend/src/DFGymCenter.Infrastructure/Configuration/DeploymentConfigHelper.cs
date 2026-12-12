using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace DFGymCenter.Infrastructure.Configuration;

/// <summary>
/// Validates CORS origins (supporting exact origins and wildcard subdomains such as https://*.vercel.app)
/// and resolves safe frontend origins from HTTP headers.
/// </summary>
public static class CorsOriginValidator
{
    public static IReadOnlyList<string> GetConfiguredOriginPatterns(IConfiguration? configuration)
    {
        if (configuration == null)
        {
            return Array.Empty<string>();
        }

        var rawOrigins = string.Join(
            ',',
            new[]
            {
                configuration["CORS_ALLOWED_ORIGINS"],
                configuration["FRONTEND_URL"]
            }.Where(s => !string.IsNullOrWhiteSpace(s)));

        return rawOrigins
            .Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(o => o.Trim().TrimEnd('/'))
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool IsOriginAllowed(string? origin, IConfiguration? configuration, bool isDevelopment = false)
    {
        if (string.IsNullOrWhiteSpace(origin) || !Uri.TryCreate(origin.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || uri.Host == "127.0.0.1")
        {
            return true;
        }

        if (isDevelopment)
        {
            return false;
        }

        var patterns = GetConfiguredOriginPatterns(configuration);
        return patterns.Any(pattern => MatchesPattern(uri, pattern));
    }

    public static string? ResolveSafeFrontendOrigin(
        string? originHeader,
        string? refererHeader,
        IConfiguration? configuration,
        bool isDevelopment = false)
    {
        var candidate = ExtractNormalizedOrigin(originHeader) ?? ExtractNormalizedOrigin(refererHeader);
        if (candidate == null)
        {
            return null;
        }

        return IsOriginAllowed(candidate, configuration, isDevelopment) ? candidate : null;
    }

    public static string? ExtractNormalizedOrigin(string? urlOrOrigin)
    {
        if (string.IsNullOrWhiteSpace(urlOrOrigin)
            || !Uri.TryCreate(urlOrOrigin.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return $"{uri.Scheme.ToLowerInvariant()}://{uri.Authority.ToLowerInvariant()}";
    }

    private static bool MatchesPattern(Uri originUri, string pattern)
    {
        var normalizedOrigin = $"{originUri.Scheme}://{originUri.Authority}".TrimEnd('/');
        if (!pattern.Contains('*', StringComparison.Ordinal))
        {
            return string.Equals(pattern.TrimEnd('/'), normalizedOrigin, StringComparison.OrdinalIgnoreCase);
        }

        var schemeSplit = pattern.Split("://", 2, StringSplitOptions.None);
        if (schemeSplit.Length != 2)
        {
            return false;
        }

        var expectedScheme = schemeSplit[0];
        if (!originUri.Scheme.Equals(expectedScheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var authorityAndPath = schemeSplit[1].Split('/', 2, StringSplitOptions.None)[0];
        var hostPort = authorityAndPath.Split(':', 2, StringSplitOptions.None);
        var hostPattern = hostPort[0];
        if (hostPort.Length == 2)
        {
            if (!int.TryParse(hostPort[1], out var expectedPort) || originUri.Port != expectedPort)
            {
                return false;
            }
        }
        else if (!originUri.IsDefaultPort)
        {
            return false;
        }

        var regexPattern = "^" + Regex.Escape(hostPattern).Replace("\\*", "[a-z0-9.-]+") + "$";
        return Regex.IsMatch(originUri.Host, regexPattern, RegexOptions.IgnoreCase);
    }
}

/// <summary>
/// Resolves payment gateway return URLs safely across local dev, Docker Compose, and cloud deployments.
/// </summary>
public static class PaymentReturnUrlResolver
{
    public const string DefaultLocalReturnUrl = "http://localhost:5173/payment-return";

    public static string Resolve(string? contextReturnUrl, string? configuredReturnUrl, IConfiguration? configuration)
    {
        if (!string.IsNullOrWhiteSpace(contextReturnUrl))
        {
            return contextReturnUrl.Trim();
        }

        if (!string.IsNullOrWhiteSpace(configuredReturnUrl) && !IsDefaultLocalUrl(configuredReturnUrl))
        {
            return configuredReturnUrl.Trim();
        }

        var envReturnUrl = FirstNonEmpty(
            Environment.GetEnvironmentVariable("PAYMENT_RETURN_URL"),
            configuration?["PAYMENT_RETURN_URL"]);
        if (!string.IsNullOrWhiteSpace(envReturnUrl))
        {
            return envReturnUrl.Trim();
        }

        var frontendUrl = FirstNonEmpty(
            Environment.GetEnvironmentVariable("FRONTEND_URL"),
            configuration?["FRONTEND_URL"]);
        var normalizedFrontendOrigin = CorsOriginValidator.ExtractNormalizedOrigin(frontendUrl);
        if (!string.IsNullOrWhiteSpace(normalizedFrontendOrigin))
        {
            return $"{normalizedFrontendOrigin}/payment-return";
        }

        return string.IsNullOrWhiteSpace(configuredReturnUrl)
            ? DefaultLocalReturnUrl
            : configuredReturnUrl.Trim();
    }

    private static bool IsDefaultLocalUrl(string url) =>
        string.Equals(url.Trim().TrimEnd('/'), DefaultLocalReturnUrl, StringComparison.OrdinalIgnoreCase);

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
