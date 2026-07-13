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

/// <summary>Finds or installs the Node.js runtime used by AuthBridge.</summary>
public static class NodeHelper
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public static string PortableInstallDirectory =>
        Path.Combine(Constants.SavePath, "node");

    public static string? ResolveNodeExecutable()
    {
        var executableName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "node.exe" : "node";

        var bundledPath = Path.Combine(LocalServerHelper.LocalServerPath, "node", executableName);
        if (File.Exists(bundledPath))
            return bundledPath;

        var portablePath = Path.Combine(PortableInstallDirectory, executableName);
        if (File.Exists(portablePath))
            return portablePath;

        var systemPath = GetSystemNodePath();
        if (!string.IsNullOrEmpty(systemPath))
            return systemPath;

        return null;
    }

    public static bool IsInstalled() => !string.IsNullOrEmpty(ResolveNodeExecutable());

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

        var nodeBin = Path.Combine(PortableInstallDirectory, "bin", "node");
        if (File.Exists(nodeBin))
            MakeExecutable(nodeBin);

        TryDeleteDirectory(tempExtract);
    }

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
