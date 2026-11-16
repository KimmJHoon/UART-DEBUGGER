using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using JH_PACKAGE.Models;
using JH_PACKAGE.ViewModels;

namespace JH_PACKAGE.Views;

public partial class PackagerView : UserControl
{
    public PackagerView()
    {
        InitializeComponent();
    }

    private PackagerViewModel? Vm => DataContext as PackagerViewModel;

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        if (Vm == null) return;
        if ((sender as Button)?.DataContext is not PackagerSlot slot) return;

        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("LED NC 파일") { Patterns = new[] { "*.nc" } },
                new FilePickerFileType("모든 파일") { Patterns = new[] { "*.*" } }
            }
        });

        if (files.Count > 0 && files[0].TryGetLocalPath() is string path)
            Vm.LoadSlotFile(slot, path);
    }

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        if (Vm == null) return;
        var win = TopLevel.GetTopLevel(this) as Window;
        if (win == null) return;

        var image = Vm.BuildPackage(out var error);
        if (image == null)
        {
            await MessageBox.Show(win, "추출 불가", error ?? "알 수 없는 오류");
            return;
        }

        var file = await win.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "HDE-1000 LED.bin",
            DefaultExtension = "bin",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("바이너리 이미지") { Patterns = new[] { "*.bin" } }
            }
        });

        if (file?.TryGetLocalPath() is string path)
        {
            File.WriteAllBytes(path, image);
            await MessageBox.Show(win, "추출 완료",
                $"{Path.GetFileName(path)}\n{image.Length / 1024.0:F2} KB 저장 완료");
        }
    }

    private async void OnDetailClick(object? sender, RoutedEventArgs e)
    {
        if (Vm == null) return;
        var win = TopLevel.GetTopLevel(this) as Window;
        if (win == null) return;

        var image = Vm.BuildPackage(out var error);
        if (image == null)
        {
            await MessageBox.Show(win, "상세보기 불가", error ?? "알 수 없는 오류");
            return;
        }

        var detail = new DetailWindow(image);
        await detail.ShowDialog(win);
    }
}
