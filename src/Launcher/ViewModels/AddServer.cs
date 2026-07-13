using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;

using Launcher.Extensions;
using Launcher.Helpers;
using Launcher.Models;

using NLog;

namespace Launcher.ViewModels;

public partial class AddServer : Popup
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private readonly ServerInfo? _editingInfo;

    [Required]
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [CustomValidation(typeof(AddServer), nameof(ValidateServerUrl))]
    private string serverUrl = string.Empty;

    [ObservableProperty]
    private string serverName = string.Empty;

    [ObservableProperty]
    private string serverDescription = string.Empty;

    [ObservableProperty]
    private string iconColor = string.Empty;

    public string[] IconColors => Server.IconColors;

    public bool IsEditMode => _editingInfo is not null;

    public string DialogTitle => IsEditMode ? "Edit Server" : "Add Server";
    public string DialogSubtitle => IsEditMode
        ? "Update this server's details and list icon."
        : "Connect the launcher to a Free Realms server manifest.";
    public string ConfirmText => IsEditMode ? "Save" : App.GetText("Text.Add");

    public AddServer()
    {
        View = new Views.AddServer
        {
            DataContext = this
        };
    }

    public AddServer(ServerInfo info)
    {
        _editingInfo = info;

        ServerUrl = info.Url;
        ServerName = info.Name;
        ServerDescription = info.Description;
        IconColor = info.IconColor;

        View = new Views.AddServer
        {
            DataContext = this
        };
    }

    public static ValidationResult? ValidateServerUrl(string serverUrl, ValidationContext context)
    {
        if (string.IsNullOrWhiteSpace(serverUrl))
            return new ValidationResult(App.GetText("Text.Add_Server.InvalidServerUrl1", "<empty>"));

        serverUrl = serverUrl.Trim();

        if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out var serverUri))
            return new ValidationResult(App.GetText("Text.Add_Server.InvalidServerUrl1", serverUrl));

        if (serverUri.Scheme != Uri.UriSchemeHttp && serverUri.Scheme != Uri.UriSchemeHttps)
            return new ValidationResult(App.GetText("Text.Add_Server.InvalidServerUrl2", serverUrl));

        return ValidationResult.Success;
    }

    public override Task<bool> ProcessAsync()
    {
        ProgressDescription = App.GetText("Text.Add_Server.Loading");

        return IsEditMode ? OnEditServerAsync() : OnAddServerAsync();
    }

    private Task<bool> OnEditServerAsync()
    {
        try
        {
            _editingInfo!.Url = ServerUrl.Trim();
            _editingInfo.Name = ServerName.Trim();
            _editingInfo.Description = ServerDescription;
            _editingInfo.IconColor = IconColor ?? string.Empty;

            Settings.Instance.Save();

            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "An exception occurred while updating server.");

            App.AddNotification("An error occurred while updating server.", true);

            return Task.FromResult(false);
        }
    }

    private async Task<bool> OnAddServerAsync()
    {
        try
        {
            ServerUrl = ServerUrl.Trim();

            var result = await HttpHelper.GetServerManifestAsync(ServerUrl);

            if (result.Result != ManifestResult.Success || result.ServerManifest is null)
            {
                App.AddNotification($"""
                                     Could not add the server.
                                     {result.Error}
                                     """, true);

                return false;
            }

            var serverManifest = result.ServerManifest;

            if (string.IsNullOrEmpty(serverManifest.Name))
            {
                App.AddNotification("""
                                    Could not add the server.
                                    Server name is missing in manifest.
                                    """, true);

                return false;
            }

            if (!TryCreateSavePath(serverManifest.Name, out var savePath))
            {
                App.AddNotification("""
                                    Could not add the server.
                                    Failed to create a save path for the server.
                                    """, true);

                return false;
            }

            var serverInfo = new ServerInfo
            {
                Url = ServerUrl,

                Name = serverManifest.Name,
                Description = serverManifest.Description,

                WebApiUrl = serverManifest.WebApiUrl,
                LoginServer = serverManifest.LoginServer,

                SavePath = savePath
            };

            Settings.Instance.ServerInfoList.Add(serverInfo);
            Settings.Instance.Save();

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "An exception occurred while adding server.");

            App.AddNotification("An error occurred while adding server.", true);

            return false;
        }
    }

    private static bool TryCreateSavePath(string name, out string path)
    {
        path = string.Empty;
        try
        {
            var validName = name.ToValidDirectoryName();
            var basePath = Path.Combine(Constants.SavePath, Constants.ServersDirectory);
            Directory.CreateDirectory(basePath);

            int counter = 1;
            string currentName = validName;

            while (true)
            {
                var candidatePath = Path.Combine(basePath, currentName);
                if (!Directory.Exists(candidatePath))
                {
                    Directory.CreateDirectory(candidatePath);
                    path = candidatePath;
                    return true;
                }
                currentName = $"{validName}_{counter++}";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to create save path.");
            return false;
        }
    }
}