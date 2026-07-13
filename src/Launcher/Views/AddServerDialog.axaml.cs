using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Launcher.Views;

public partial class AddServerDialog : Window
{
    private readonly ViewModels.AddServer _viewModel;

    public AddServerDialog()
        : this(new ViewModels.AddServer())
    {
    }

    public AddServerDialog(ViewModels.AddServer viewModel)
    {
        _viewModel = viewModel;
        DataContext = _viewModel;

        InitializeComponent();

        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        if (_viewModel.IsEditMode)
        {
            Title = "Edit Server";
            MinHeight = Height = 600;
        }
    }

    private async void OnAddClick(object? sender, RoutedEventArgs e)
    {
        if (!_viewModel.Validate())
            return;

        _viewModel.InProgress = true;
        var finished = await _viewModel.ProcessAsync();
        _viewModel.InProgress = false;

        if (finished)
            Close(true);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel.InProgress)
            return;

        Close(false);
    }
}
