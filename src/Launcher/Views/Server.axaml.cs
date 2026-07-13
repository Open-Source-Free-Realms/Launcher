using System;
using System.Diagnostics;

using Avalonia.Controls;

namespace Launcher.Views;

public partial class Server : UserControl
{
    public Server()
    {
        InitializeComponent();
    }

    protected override async void OnDataContextBeginUpdate()
    {
        try
        {
            if (DataContext is not ViewModels.Server server)
                return;

            await server.OnShowAsync();

        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }
}