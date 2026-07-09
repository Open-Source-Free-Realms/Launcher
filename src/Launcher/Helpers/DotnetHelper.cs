using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using NLog;

namespace Launcher.Helpers;

/// <summary>
/// Detects the .NET runtime required by the bundled local server and, when missing,
/// installs a portable copy via the official cross-platform dotnet-install script.
/// Works on both Windows and Linux/macOS.
/// </summary>
public static class DotnetHelper
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Directory where a portable .NET runtime is installed when the system does not provide one.
    /// </summary>
    public static string PortableInstallDirectory =>
        Path.Combine(Constants.SavePath, "dotnet");

    /// <summary>
    /// Resolves the dotnet executable the launcher should use to run the local server.
    /// Prefers a previously installed portable copy, then falls back to a system install.
    /// Returns null if no runtime is available.
    /// </summary>
    public static string? ResolveDotnetExecutable()
    {
        var executableName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "dotnet.exe" : "dotnet";

        var portablePath = Path.Combine(PortableInstallDirectory, executableName);
        if (File.Exists(portablePath))
            return portablePath;

        var systemPath = GetSystemDotnetPath();
        if (!string.IsNullOrEmpty(systemPath))
            return systemPath;

        return null;
    }

    /// <summary>
    /// Returns true if a .NET runtime matching <see cref="Constants.DotnetRequiredVersion"/> is available.
    /// </summary>
    public static bool IsRuntimeInstalled()
    {
        var dotnet = ResolveDotnetExecutable();
        if (string.IsNullOrEmpty(dotnet))
            return false;

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = dotnet,
                Arguments = "--list-runtimes",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process == null)
                return false;

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            // Each line looks like: "Microsoft.NETCore.App 9.0.1 [path]"
            return output
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Any(line => line.Contains("Microsoft.NETCore.App", StringComparison.OrdinalIgnoreCase) &&
                             line.Contains(Constants.DotnetRequiredVersion, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to query installed .NET runtimes.");
            return false;
        }
    }

    /// <summary>
    /// Downloads and installs a portable .NET runtime into <see cref="PortableInstallDirectory"/>.
    /// Uses the official dotnet-install.ps1 (Windows) or dotnet-install.sh (Unix) script.
    /// </summary>
    public static async Task<bool> InstallRuntimeAsync(
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            Directory.CreateDirectory(PortableInstallDirectory);

            var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            var scriptUrl = isWindows
                ? Constants.DotnetInstallScriptUrlWindows
                : Constants.DotnetInstallScriptUrlUnix;

            var scriptExtension = isWindows ? ".ps1" : ".sh";
            var scriptPath = Path.Combine(Path.GetTempPath(), $"dotnet-install{scriptExtension}");

            _logger.Info("Downloading .NET install script from '{Url}'.", scriptUrl);

            await DownloadHelper.DownloadFileAsync(scriptUrl, scriptPath, progress, cancellationToken);

            ProcessStartInfo startInfo;

            if (isWindows)
            {
                startInfo = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments =
                        $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" " +
                        $"-Channel {Constants.DotnetRuntimeChannel} -Runtime dotnet " +
                        $"-InstallDir \"{PortableInstallDirectory}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
            }
            else
            {
                // Ensure the script is executable.
                MakeExecutable(scriptPath);

                startInfo = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments =
                        $"\"{scriptPath}\" " +
                        $"--channel {Constants.DotnetRuntimeChannel} --runtime dotnet " +
                        $"--install-dir \"{PortableInstallDirectory}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
            }

            _logger.Info("Installing portable .NET runtime to '{Dir}'.", PortableInstallDirectory);

            using var process = Process.Start(startInfo);
            if (process == null)
            {
                _logger.Error("Failed to start the .NET install process.");
                return false;
            }

            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                var error = await process.StandardError.ReadToEndAsync(cancellationToken);
                _logger.Error("The .NET install script exited with code {Code}: {Error}", process.ExitCode, error);
                return false;
            }

            return IsRuntimeInstalled();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to install the .NET runtime.");
            return false;
        }
    }

    private static string? GetSystemDotnetPath()
    {
        try
        {
            var locator = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "where" : "which";

            var startInfo = new ProcessStartInfo
            {
                FileName = locator,
                Arguments = "dotnet",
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
}
