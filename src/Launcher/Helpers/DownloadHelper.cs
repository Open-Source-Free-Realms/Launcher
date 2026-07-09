using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Launcher.Helpers;

/// <summary>
/// Reports download progress as bytes received out of the total (when known).
/// </summary>
public readonly record struct DownloadProgress(long BytesReceived, long? TotalBytes)
{
    public double? Percentage =>
        TotalBytes is > 0 ? (double)BytesReceived / TotalBytes.Value * 100d : null;

    public double ReceivedMegabytes => BytesReceived / 1024d / 1024d;

    public double? TotalMegabytes => TotalBytes is > 0 ? TotalBytes.Value / 1024d / 1024d : null;

    /// <summary>
    /// Human-readable progress, e.g. "12.3 MB / 30.0 MB (41%)" or "12.3 MB" when total is unknown.
    /// </summary>
    public override string ToString()
    {
        if (TotalMegabytes is { } total && Percentage is { } pct)
            return $"{ReceivedMegabytes:F1} MB / {total:F1} MB ({pct:F0}%)";

        return $"{ReceivedMegabytes:F1} MB";
    }
}

public static class DownloadHelper
{
    /// <summary>
    /// Downloads a file to <paramref name="destinationPath"/> while reporting progress.
    /// </summary>
    public static async Task DownloadFileAsync(
        string url,
        string destinationPath,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var httpClient = new HttpClient();
        httpClient.Timeout = TimeSpan.FromMinutes(30);

        using var response = await httpClient.GetAsync(
            url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength;

        var directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        // Download to a temporary file first, then move it into place so a cancelled or
        // failed download never leaves a corrupt file at the destination.
        var tempPath = destinationPath + ".part";

        try
        {
            await using (var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var fileStream = new FileStream(
                tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long totalRead = 0;
                int read;

                // Throttle progress reports so the UI isn't flooded.
                var lastReport = DateTime.MinValue;

                while ((read = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    totalRead += read;

                    var now = DateTime.UtcNow;
                    if (progress != null && (now - lastReport).TotalMilliseconds >= 100)
                    {
                        progress.Report(new DownloadProgress(totalRead, totalBytes));
                        lastReport = now;
                    }
                }

                progress?.Report(new DownloadProgress(totalRead, totalBytes));
            }

            // Atomically replace any existing file at the destination.
            File.Move(tempPath, destinationPath, overwrite: true);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Ignore cleanup failures.
        }
    }
}
