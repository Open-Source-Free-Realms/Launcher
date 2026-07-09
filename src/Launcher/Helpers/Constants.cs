using System;
using System.IO;

namespace Launcher.Helpers;

public static class Constants
{
    public const string LogFile = "Launcher.log";
    public const string SettingsFile = "Launcher.xml";

    public const string SaveDirectory = "OSFRLauncher";
    public const string ServersDirectory = "Servers";

    public const string ClientExecutableName = "FreeRealms.exe";
    public const string DirectXDownloadUrl = "https://www.microsoft.com/download/details.aspx?id=35";

    // Local server
    public const string LocalServerDirectory = "local_server";
    public const string LocalServerStartScriptWindows = "start_server.bat";
    public const string LocalServerStartScriptUnix = "start_server.sh";

    // Node.js portable download URLs
    public const string NodeDownloadUrlWindows = "https://nodejs.org/dist/v20.18.0/node-v20.18.0-win-x64.zip";
    public const string NodeDownloadUrlOsx = "https://nodejs.org/dist/v20.18.0/node-v20.18.0-darwin-x64.tar.gz";
    public const string NodeDownloadUrlLinux = "https://nodejs.org/dist/v20.18.0/node-v20.18.0-linux-x64.tar.xz";

    // .NET portable download
    public const string DotnetRequiredVersion = "9.0";
    public const string DotnetRuntimeChannel = "9.0";
    public const string DotnetInstallScriptUrlWindows = "https://dot.net/v1/dotnet-install.ps1";
    public const string DotnetInstallScriptUrlUnix = "https://dot.net/v1/dotnet-install.sh";

    public static readonly string LogsDirectory = Path.Combine(AppContext.BaseDirectory, "logs");

    public static readonly string SavePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                SaveDirectory);
}