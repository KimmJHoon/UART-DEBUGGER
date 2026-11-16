using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace JH_PACKAGE.Views;

/// <summary>디자인 md 톤의 간단한 모달 알림창.</summary>
public static class MessageBox
{
    public static Task Show(Window owner, string title, string message)
    {
        var dlg = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.Parse("#ffffff"))
        };

        var header = new TextBlock
        {
            Text = title,
            FontFamily = new FontFamily("SF Pro Display, Inter, Segoe UI, sans-serif"),
            FontSize = 21,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#1d1d1f"))
        };

        var body = new TextBlock
        {
            Text = message,
            FontFamily = new FontFamily("SF Pro Text, Inter, Segoe UI, sans-serif"),
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.Parse("#333333"))
        };

        var ok = new Button
        {
            Content = "확인",
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = new SolidColorBrush(Color.Parse("#0066cc")),
            Foreground = Brushes.White,
            CornerRadius = new Avalonia.CornerRadius(9999),
            Padding = new Avalonia.Thickness(22, 10)
        };
        ok.Click += (_, _) => dlg.Close();

        dlg.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(28),
            Spacing = 16,
            Children = { header, body, ok }
        };

        return dlg.ShowDialog(owner);
    }
}
