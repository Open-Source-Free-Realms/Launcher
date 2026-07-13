using System;
using System.IO;
using System.Threading.Tasks;
using System.Xml.Serialization;

using Avalonia.Collections;
using Avalonia.Platform.Storage;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Launcher.Helpers;
using Launcher.Models;
using Launcher.Services;

using NLog;

namespace Launcher.ViewModels;

public partial class Settings : ObservableObject
{
    private static readonly string _savePath = Path.Combine(Constants.SavePath, Constants.SettingsFile);
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private static readonly Lazy<Settings> _instance = new(Create());

    [ObservableProperty]
    private bool discordActivity = true;

    [ObservableProperty]
    private bool parallelDownload = true;

    [ObservableProperty]
    private int downloadThreads = Math.Max(1, MaxDownloadThreads / 2);
    public static int MaxDownloadThreads => Environment.ProcessorCount;

    [XmlIgnore]
    public string SaveDirectoryPath => Constants.SavePath;

    [XmlIgnore]
    public string ServersDirectoryPath => Path.Combine(Constants.SavePath, Constants.ServersDirectory);

    [XmlIgnore]
    public string LogsDirectoryPath => Constants.LogsDirectory;

    [XmlIgnore]
    public string SettingsFileName => Constants.SettingsFile;

    [XmlIgnore]
    public string ClientExecutableName => Constants.ClientExecutableName;

    [XmlIgnore]
    public string DotnetRuntimeChannel => Constants.DotnetRuntimeChannel;

    [XmlIgnore]
    public string DotnetPortableDirectory => DotnetHelper.PortableInstallDirectory;

    [XmlIgnore]
    public string NodePortableDirectory => NodeHelper.PortableInstallDirectory;

    [XmlIgnore]
    public string LocalServerDirectoryName => Constants.LocalServerDirectory;

    [XmlIgnore]
    public string LocalServerPath => LocalServerHelper.LocalServerPath;

    [XmlIgnore]
    public string LocalServerWindowsScript => Constants.LocalServerStartScriptWindows;

    [XmlIgnore]
    public string LocalServerUnixScript => Constants.LocalServerStartScriptUnix;

    [XmlIgnore]
    public string ProcessorCountText => Environment.ProcessorCount.ToString();

    [XmlIgnore]
    public string OperatingSystemText => Environment.OSVersion.ToString();

    [XmlIgnore]
    public string RuntimeVersionText => Environment.Version.ToString();

    [XmlIgnore]
    public string ProcessArchitectureText => System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString();

    [XmlIgnore]
    public string OSArchitectureText => System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString();

    [XmlIgnore]
    public string ResolvedDotnetExecutable => DotnetHelper.ResolveDotnetExecutable() ?? "Not found";

    [XmlIgnore]
    public string ResolvedNodeExecutable => NodeHelper.ResolveNodeExecutable() ?? "Not found";

    [XmlIgnore]
    public string LocalServerAvailableText => LocalServerHelper.IsAvailable() ? "Available" : "Not available";

    [RelayCommand]
    public Task OpenSaveDirectoryAsync()
        => OpenDirectoryAsync(SaveDirectoryPath, "launcher data folder", createIfMissing: true);

    [RelayCommand]
    public Task OpenServersDirectoryAsync()
        => OpenDirectoryAsync(ServersDirectoryPath, "servers folder", createIfMissing: true);

    [RelayCommand]
    public Task OpenLogsDirectoryAsync()
        => OpenDirectoryAsync(LogsDirectoryPath, "logs folder", createIfMissing: true);

    [RelayCommand]
    public Task OpenLocalServerDirectoryAsync()
        => OpenDirectoryAsync(LocalServerPath, "local server folder", createIfMissing: false);

    [RelayCommand]
    public Task OpenNodePortableDirectoryAsync()
        => OpenDirectoryAsync(NodePortableDirectory, "portable Node folder", createIfMissing: true);

    [RelayCommand]
    public Task OpenDotnetPortableDirectoryAsync()
        => OpenDirectoryAsync(DotnetPortableDirectory, "portable .NET folder", createIfMissing: true);

    [RelayCommand]
    public Task CheckForUpdatesAsync()
        => App.CheckForUpdatesAsync();

    private static async Task OpenDirectoryAsync(string path, string displayName, bool createIfMissing)
    {
        bool result;

        try
        {
            if (createIfMissing)
                Directory.CreateDirectory(path);
            else if (!Directory.Exists(path))
            {
                App.AddNotification($"The {displayName} does not exist yet.", true);
                return;
            }

            var window = App.GetWindow();
            var directoryInfo = new DirectoryInfo(path);

            result = await window.Launcher.LaunchDirectoryInfoAsync(directoryInfo);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error opening {DisplayName}: {Path}.", displayName, path);
            result = false;
        }

        if (!result)
            App.AddNotification($"Unable to open {displayName}.", true);
    }

    [ObservableProperty]
    private LocaleType locale = LocaleType.en_US;

    [ObservableProperty]
    private string displayName = "CoderA";

    [ObservableProperty]
    private bool advancedSettingsEnabled = false;

    [ObservableProperty]
    private AvaloniaList<ServerInfo> serverInfoList = [];

    public event EventHandler? LocaleChanged;
    public event EventHandler? DiscordActivityChanged;

    private Settings() { }

    private static Settings Create()
    {
        if (!File.Exists(_savePath))
            return new Settings();

        if (!XmlHelper.TryDeserialize(_savePath, out Settings? settings))
        {
            _logger.Error("Failed to deserialize settings from '{Path}'.", _savePath);

            return new Settings();
        }

        return settings;
    }

    [XmlIgnore]
    public static Settings Instance => _instance.Value;

    public void Save()
    {
        if (!XmlHelper.TrySerialize(Instance, _savePath))
        {
            _logger.Error("Failed to serialize and save settings to '{Path}'.", _savePath);
        }
    }

    partial void OnLocaleChanged(LocaleType value)
        => LocaleChanged?.Invoke(this, EventArgs.Empty);

    partial void OnDiscordActivityChanged(bool value)
    {
        if (value)
            DiscordService.Start();
        else
            DiscordService.Stop();

        DiscordActivityChanged?.Invoke(this, EventArgs.Empty);
    }
}