using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using JH_PACKAGE.Models;

namespace JH_PACKAGE.Views;

public partial class DetailWindow : Window
{
    private const uint FlashBase = 0x08100000;

    public DetailWindow()
    {
        InitializeComponent();
    }

    public DetailWindow(byte[] image) : this()
    {
        SizeText.Text = $"총 용량: {image.Length / 1024.0:F2} KB / 1024 KB";

        var sb = new StringBuilder();
        sb.AppendLine(LedBarPackage.GetPackageInfo(image));
        sb.AppendLine("──────────────────────────────────────────");
        sb.AppendLine();
        AppendHexDump(sb, image);
        HexText.Text = sb.ToString();
    }

    private static void AppendHexDump(StringBuilder sb, byte[] data)
    {
        for (int i = 0; i < data.Length; i += 16)
        {
            sb.Append($"{FlashBase + (uint)i:X8}  ");

            var ascii = new StringBuilder();
            for (int j = 0; j < 16; j++)
            {
                if (i + j < data.Length)
                {
                    byte b = data[i + j];
                    sb.Append($"{b:X2} ");
                    ascii.Append(b >= 0x20 && b <= 0x7E ? (char)b : '.');
                }
                else
                {
                    sb.Append("   ");
                    ascii.Append(' ');
                }
                if (j == 7) sb.Append(' ');
            }

            sb.Append(' ');
            sb.AppendLine(ascii.ToString());
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
