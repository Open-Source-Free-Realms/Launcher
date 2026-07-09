using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

using NLog;

using NuGet.Versioning;

namespace Launcher.Helpers;

/// <summary>
/// Checks GitHub releases for a newer launcher version. Does not download or install
/// anything itself; the caller decides whether to open the releases page in a browser.
/// </summary>
public static class UpdateHelper
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public sealed record UpdateCheckResult(bool IsUpdateAvailable, string? LatestVersion, string? ReleaseUrl);

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("prerelease")]
        public bool Prerelease { get; set; }

        [JsonPropertyName("draft")]
        public bool Draft { get; set; }
    }

    /// <summary>
    /// Queries the latest GitHub release and compares it against the current version.
    /// </summary>
    /// <param name="apiUrl">GitHub API URL, e.g. https://api.github.com/repos/MyRealms/OSFRJS-Launcher/releases/latest</param>
    public static async Task<UpdateCheckResult> CheckForUpdateAsync(
        string apiUrl,
        SemanticVersion currentVersion,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromSeconds(15);
            httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OSFR-Launcher");
            httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            var release = await httpClient.GetFromJsonAsync<GitHubRelease>(apiUrl, cancellationToken);

            if (release?.TagName is null || release.Draft)
                return new UpdateCheckResult(false, null, null);

            // Tags are usually like "v1.2.0" or "1.2.0".
            var tag = release.TagName.TrimStart('v', 'V');

            if (!SemanticVersion.TryParse(tag, out var latestVersion))
            {
                _logger.Warn("Could not parse latest release tag '{Tag}' as a version.", release.TagName);
                return new UpdateCheckResult(false, null, null);
            }

            var isNewer = latestVersion > currentVersion;

            return new UpdateCheckResult(isNewer, latestVersion.ToString(), release.HtmlUrl);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to check for launcher updates.");
            return new UpdateCheckResult(false, null, null);
        }
    }
}
