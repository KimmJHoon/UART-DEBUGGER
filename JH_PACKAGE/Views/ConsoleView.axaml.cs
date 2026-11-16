using Avalonia.Controls;
using Avalonia.Interactivity;

namespace JH_PACKAGE.Views;

public partial class ConsoleView : UserControl
{
    public ConsoleView()
    {
        InitializeComponent();
    }

    private async void OnManageHostsClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window win) return;
        await new SshHostWindow().ShowDialog(win);
    }
}
