using System;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Avalonia.Collections;
using Avalonia.Platform.Storage;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Launcher.Helpers;
using Launcher.Models;
using Launcher.Services;

using NLog;

using Velopack;

namespace Launcher.ViewModels;

public partial class Main : ObservableObject
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    [ObservableProperty]
    private Popup? popup;

    [ObservableProperty]
    private Server? activeServer;

    [ObservableProperty]
    private string message = string.Empty;

    [ObservableProperty]
    private SemanticVersion version = App.CurrentVersion;

    public string DisplayName => string.IsNullOrWhiteSpace(Settings.Instance.DisplayName)
        ? "CoderA"
        : Settings.Instance.DisplayName.Trim();

    public bool IsGameRunning => Servers.Any(x => x.Process is not null)
        || Helpers.LocalServerHelper.IsRunning;

    public string PlayButtonText => IsGameRunning ? "Stop Game" : "Play";

    public AvaloniaList<Server> Servers { get; } = [];
    public AvaloniaList<Notification> Notifications { get; } = [];

    public Main()
    {
#if DEBUG && DESIGNMODE
        if (Avalonia.Controls.Design.IsDesignMode)
        {
            Servers.Clear();

            for (var i = 0; i < 20; i++)
                Servers.Add(new Server());
        }
#endif

        Settings.Instance.ServerInfoList.CollectionChanged += ServerInfoList_CollectionChanged;
        Settings.Instance.DiscordActivityChanged += (_, _) => UpdateDiscordActivity();
        Settings.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Settings.DisplayName))
                OnPropertyChanged(nameof(DisplayName));
        };
    }

    // The built-in server occupies the first row.
    private const int LocalServerOffset = 1;

    private void ServerInfoList_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewStartingIndex != -1)
        {
            var serverInfo = Settings.Instance.ServerInfoList[e.NewStartingIndex];

            Servers.Insert(e.NewStartingIndex + LocalServerOffset, new Server(serverInfo, this));
        }
        else if (e.Action == NotifyCollectionChangedAction.Remove && e.OldStartingIndex != -1)
        {
            Servers.RemoveAt(e.OldStartingIndex + LocalServerOffset);
            if (ActiveServer != null && !Servers.Contains(ActiveServer))
                ActiveServer = null;
        }
    }

    public void OnLoad()
    {
        Servers.Add(Server.CreateLocal(this));

        foreach (var serverInfo in Settings.Instance.ServerInfoList)
        {
            Servers.Add(new Server(serverInfo, this));
        }
        UpdateDiscordActivity();
    }

    partial void OnActiveServerChanged(Server? value)
    {
        if (value is null)
            return;

        _ = RefreshSelectedServerAsync(value);
    }

    private async Task RefreshSelectedServerAsync(Server value)
    {
        try
        {
            await value.OnShowAsync();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error refreshing selected server.");
        }
    }

    public void RefreshRuntimeState()
    {
        OnPropertyChanged(nameof(IsGameRunning));
        OnPropertyChanged(nameof(PlayButtonText));
    }

    public void UpdateDiscordActivity()
    {
        if (!Settings.Instance.DiscordActivity)
            return;

        var serversPlaying = Servers.Where(x => x.Process is not null).Select(x => x.Info.Name);
        var playingOn = string.Join(", ", serversPlaying);

        var details = string.IsNullOrEmpty(playingOn)
            ? App.GetText("Text.Discord.Idle")
            : App.GetText("Text.Discord.Playing");

        DiscordService.UpdateActivity(details, playingOn);
    }

    [RelayCommand]
    public Task CheckForUpdates() => App.CheckForUpdatesAsync();

    [RelayCommand]
    public void ShowSettings()
    {
        var window = App.GetWindow();

        var dialog = new Views.Settings();
        dialog.ShowDialog(window);
    }

    [RelayCommand]
    public void AddServer()
    {
        var window = App.GetWindow();
        var viewModel = new AddServer();
        var dialog = new Views.AddServerDialog(viewModel);

        dialog.ShowDialog<bool?>(window);
    }

    public void EditServer(Server server)
    {
        var window = App.GetWindow();
        var viewModel = new AddServer(server.Info);
        var dialog = new Views.AddServerDialog(viewModel);

        dialog.ShowDialog<bool?>(window);
    }

    [RelayCommand]
    public Task OpenDiscordAsync() => OpenExternalUrlAsync("https://discord.gg/x7Xfz99Ydv", "Unable to open Discord link.");

    [RelayCommand]
    public Task OpenRedditAsync() => OpenExternalUrlAsync("https://www.reddit.com/r/freerealms/", "Unable to open Reddit link.");

    private static async Task OpenExternalUrlAsync(string url, string errorMessage)
    {
        bool result;

        try
        {
            var window = App.GetWindow();
            result = await window.Launcher.LaunchUriAsync(new Uri(url));
        }
        catch
        {
            result = false;
        }

        if (!result)
            App.AddNotification(errorMessage, true);
    }

    [RelayCommand]
    public async Task OpenLogsAsync()
    {
        bool result;

        try
        {
            var window = App.GetWindow();

            var directoryInfo = new DirectoryInfo(Constants.LogsDirectory);

            result = await window.Launcher.LaunchDirectoryInfoAsync(directoryInfo);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error opening logs directory.");

            result = false;
        }

        if (!result)
            App.AddNotification("Unable to open logs directory.", true);
    }

    [RelayCommand]
    public void DeleteServer()
    {
        if (ActiveServer == null || ActiveServer.IsLocalServer)
            return;

        if (ActiveServer.IsDownloading)
        {
            App.AddNotification("Cannot delete server while download is in progress.", true);
            return;
        }

        App.ShowPopup(new DeleteServer(ActiveServer.Info));
    }

    public void OnReceiveNotification(Notification notification)
    {
        if (Notifications.Count >= 3)
            Notifications.RemoveAt(0);

        Notifications.Add(notification);

        Task.Run(async () =>
        {
            await Task.Delay(3000);

            Notifications.Remove(notification);
        });
    }
}