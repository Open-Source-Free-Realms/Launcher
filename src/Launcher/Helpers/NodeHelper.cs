using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using NLog;

namespace Launcher.Helpers;

/// <summary>
/// Detects the Node.js runtime required by the AuthBridge and, when missing,
/// downloads a portable copy. Works on Windows, Linux and macOS so the user
/// never has to install anything manually.
/// </summary>
public static class NodeHelper
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Directory where a portable Node.js runtime is installed when none is found.
    /// </summary>
    public static string PortableInstallDirectory =>
        Path.Combine(Constants.SavePath, "node");

    /// <summary>
    /// Resolves the node executable, preferring the bundled copy, then a portable
    /// install, then a system install. Returns null if Node is not available.
    /// </summary>
    public static string? ResolveNodeExecutable()
    {
        var executableName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "node.exe" : "node";

        // 1. Bundled copy shipped next to the launcher (local_server/node).
        var bundledPath = Path.Combine(LocalServerHelper.LocalServerPath, "node", executableName);
        if (File.Exists(bundledPath))
            return bundledPath;

        // 2. Portable copy installed on demand.
        var portablePath = Path.Combine(PortableInstallDirectory, executableName);
        if (File.Exists(portablePath))
            return portablePath;

        // 3. System install on PATH.
        var systemPath = GetSystemNodePath();
        if (!string.IsNullOrEmpty(systemPath))
            return systemPath;

        return null;
    }

    public static bool IsInstalled() => !string.IsNullOrEmpty(ResolveNodeExecutable());

    /// <summary>
    /// Downloads and extracts a portable Node.js runtime into <see cref="PortableInstallDirectory"/>.
    /// </summary>
    public static async Task<bool> InstallAsync(
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            var isOsx = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

            var url = isWindows
                ? Constants.NodeDownloadUrlWindows
                : isOsx
                    ? Constants.NodeDownloadUrlOsx
                    : Constants.NodeDownloadUrlLinux;

            var archiveName = Path.GetFileName(new Uri(url).AbsolutePath);
            var archivePath = Path.Combine(Path.GetTempPath(), archiveName);

            _logger.Info("Downloading Node.js from '{Url}'.", url);

            await DownloadHelper.DownloadFileAsync(url, archivePath, progress, cancellationToken);

            Directory.CreateDirectory(PortableInstallDirectory);

            if (isWindows)
                await ExtractWindowsAsync(archivePath, cancellationToken);
            else
                await ExtractUnixAsync(archivePath, cancellationToken);

            return IsInstalled();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to install Node.js.");
            return false;
        }
    }

    /// <summary>
    /// The Node archives contain a top-level versioned directory (e.g. node-v20.18.0-win-x64).
    /// This flattens that into <see cref="PortableInstallDirectory"/> so node sits directly inside.
    /// </summary>
    private static async Task ExtractWindowsAsync(string archivePath, CancellationToken cancellationToken)
    {
        var tempExtract = Path.Combine(Path.GetTempPath(), $"node_extract_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempExtract);

        await Task.Run(() => ZipFile.ExtractToDirectory(archivePath, tempExtract, overwriteFiles: true), cancellationToken);

        FlattenInto(tempExtract, PortableInstallDirectory);

        TryDeleteDirectory(tempExtract);
    }

    private static async Task ExtractUnixAsync(string archivePath, CancellationToken cancellationToken)
    {
        var tempExtract = Path.Combine(Path.GetTempPath(), $"node_extract_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempExtract);

        // tar handles both .tar.xz (Linux) and .tar.gz (macOS).
        var startInfo = new ProcessStartInfo
        {
            FileName = "/bin/tar",
            Arguments = $"-xf \"{archivePath}\" -C \"{tempExtract}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(startInfo);
        if (process == null)
            throw new InvalidOperationException("Failed to start tar to extract Node.js.");

        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode != 0)
        {
            var error = await process.StandardError.ReadToEndAsync(cancellationToken);
            throw new InvalidOperationException($"tar exited with code {process.ExitCode}: {error}");
        }

        FlattenInto(tempExtract, PortableInstallDirectory);

        // Ensure the node binary is executable.
        var nodeBin = Path.Combine(PortableInstallDirectory, "bin", "node");
        if (File.Exists(nodeBin))
            MakeExecutable(nodeBin);

        TryDeleteDirectory(tempExtract);
    }

    /// <summary>
    /// Moves the contents of the single top-level directory inside <paramref name="extractRoot"/>
    /// into <paramref name="destination"/>.
    /// </summary>
    private static void FlattenInto(string extractRoot, string destination)
    {
        var topLevel = Directory.GetDirectories(extractRoot).FirstOrDefault() ?? extractRoot;

        foreach (var dir in Directory.GetDirectories(topLevel, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(topLevel, destination));

        foreach (var file in Directory.GetFiles(topLevel, "*", SearchOption.AllDirectories))
        {
            var target = file.Replace(topLevel, destination);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static string? GetSystemNodePath()
    {
        try
        {
            var locator = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "where" : "which";

            var startInfo = new ProcessStartInfo
            {
                FileName = locator,
                Arguments = "node",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process == null)
                return null;

            var path = process.StandardOutput.ReadLine();
            process.WaitForExit();

            return string.IsNullOrWhiteSpace(path) ? null : path.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static void MakeExecutable(string path)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "/bin/chmod",
                Arguments = $"+x \"{path}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            process?.WaitForExit();
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to mark '{Path}' as executable.", path);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to delete temporary directory '{Path}'.", path);
        }
    }
}
