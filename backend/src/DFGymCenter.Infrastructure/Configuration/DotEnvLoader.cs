using System.Collections.Concurrent;

namespace DFGymCenter.Infrastructure.Configuration;

/// <summary>
/// Discovers and parses .env.local / .env files upward from the working and app base directories.
/// </summary>
public static class DotEnvLoader
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> EnvFileCache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Populates process environment variables from .env.local and .env files
    /// without overwriting variables that are already set.
    /// </summary>
    public static void LoadIfMissing(IEnumerable<string>? searchRoots = null)
    {
        foreach (var filePath in FindDotEnvFiles(searchRoots))
        {
            var entries = ParseFile(filePath);
            foreach (var (key, value) in entries)
            {
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key)) &&
                    !string.IsNullOrWhiteSpace(value))
                {
                    Environment.SetEnvironmentVariable(key, value);
                }
            }
        }
    }

    /// <summary>
    /// Reads a variable from discovered .env.local / .env files without mutating process env.
    /// </summary>
    public static string? TryGetValue(string key, IEnumerable<string>? searchRoots = null)
    {
        foreach (var filePath in FindDotEnvFiles(searchRoots))
        {
            var values = EnvFileCache.GetOrAdd(filePath, ParseFile);
            if (values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>
    /// Parses KEY=VALUE entries from a .env file.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseFile(string filePath)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in File.ReadLines(filePath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            var eqIndex = line.IndexOf('=');
            if (eqIndex <= 0)
            {
                continue;
            }

            var key = line[..eqIndex].Trim();
            var value = line[(eqIndex + 1)..].Trim();

            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
            {
                value = value[1..^1];
            }

            if (!string.IsNullOrEmpty(key))
            {
                result[key] = value;
            }
        }

        return result;
    }

    private static IEnumerable<string> FindDotEnvFiles(IEnumerable<string>? searchRoots)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = searchRoots ?? new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };

        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            var current = new DirectoryInfo(root);
            for (var depth = 0; current is not null && depth < 8; depth++, current = current.Parent)
            {
                foreach (var fileName in new[] { ".env.local", ".env" })
                {
                    var candidate = Path.Combine(current.FullName, fileName);
                    if (seen.Add(candidate) && File.Exists(candidate))
                    {
                        yield return candidate;
                    }
                }
            }
        }
    }
}
