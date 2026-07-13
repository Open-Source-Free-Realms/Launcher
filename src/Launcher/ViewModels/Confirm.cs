using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Launcher.ViewModels;

public partial class Confirm : Popup
{
    private readonly TaskCompletionSource<bool> _result = new();

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string message;

    [ObservableProperty]
    private string yesText;

    [ObservableProperty]
    private string noText;

    public Task<bool> ResultTask => _result.Task;

    public Confirm(string title, string message, string? yesText = null, string? noText = null)
    {
        Title = title;
        Message = message;
        YesText = yesText ?? App.GetText("Text.Yes");
        NoText = noText ?? App.GetText("Text.No");

        View = new Views.Confirm
        {
            DataContext = this
        };
    }

    public override Task<bool> ProcessAsync()
    {
        _result.TrySetResult(true);
        return Task.FromResult(true);
    }

    public void SetCancelled() => _result.TrySetResult(false);
}
