using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

using NLog;

namespace Launcher.Helpers;

/// <summary>Controls the bundled Sanctuary server and AuthBridge.</summary>
public static class LocalServerHelper
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private static Process? _serverProcess;

    public static bool IsRunning => _serverProcess is { HasExited: false };

    public static string LocalServerPath =>
        Path.Combine(AppContext.BaseDirectory, Constants.LocalServerDirectory);

    public static bool IsAvailable()
    {
        var scriptName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? Constants.LocalServerStartScriptWindows
            : Constants.LocalServerStartScriptUnix;

        return File.Exists(Path.Combine(LocalServerPath, scriptName));
    }

    public static bool Start()
    {
        if (IsRunning)
        {
            _logger.Info("Local server is already running.");
            return true;
        }

        if (!IsAvailable())
        {
            _logger.Error("Local server is not available at '{Path}'.", LocalServerPath);
            return false;
        }

        var dotnet = DotnetHelper.ResolveDotnetExecutable();
        if (string.IsNullOrEmpty(dotnet))
        {
            _logger.Error("Cannot start the local server: no .NET runtime is available.");
            return false;
        }

        try
        {
            var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

            var scriptName = isWindows
                ? Constants.LocalServerStartScriptWindows
                : Constants.LocalServerStartScriptUnix;

            var scriptPath = Path.Combine(LocalServerPath, scriptName);

            var startInfo = new ProcessStartInfo
            {
                WorkingDirectory = LocalServerPath,
                UseShellExecute = true
            };

            if (isWindows)
            {
                startInfo.FileName = scriptPath;
            }
            else
            {
                startInfo.FileName = "/bin/bash";
                startInfo.Arguments = $"\"{scriptPath}\"";
            }

            startInfo.Environment["DOTNET_ROOT"] = Path.GetDirectoryName(dotnet) ?? string.Empty;

            var node = NodeHelper.ResolveNodeExecutable();
            if (!string.IsNullOrEmpty(node))
                startInfo.Environment["NODE_EXE"] = node;

            _serverProcess = Process.Start(startInfo);

            if (_serverProcess == null)
            {
                _logger.Error("Failed to start the local server process.");
                return false;
            }

            _logger.Info("Local server started (PID {Pid}).", _serverProcess.Id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "An exception occurred while starting the local server.");
            return false;
        }
    }

    public static void Stop()
    {
        if (_serverProcess is { HasExited: false })
        {
            try
            {
                _serverProcess.Kill(entireProcessTree: true);
                _logger.Info("Local server stopped.");
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to stop the local server cleanly.");
            }
        }

        _serverProcess?.Dispose();
        _serverProcess = null;
    }
}
