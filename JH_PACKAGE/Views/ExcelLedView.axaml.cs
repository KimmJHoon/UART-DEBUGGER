using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using JH_PACKAGE.ViewModels;

namespace JH_PACKAGE.Views;

public partial class ExcelLedView : UserControl
{
    public ExcelLedView()
    {
        InitializeComponent();
    }

    private ExcelLedViewModel? Vm => DataContext as ExcelLedViewModel;

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        if (Vm == null) return;
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Excel 파일") { Patterns = new[] { "*.xlsx", "*.xlsm" } },
                new FilePickerFileType("모든 파일") { Patterns = new[] { "*.*" } }
            }
        });

        if (files.Count > 0 && files[0].TryGetLocalPath() is string path)
            Vm.LoadWorkbook(path);
    }

    private async void OnConvertClick(object? sender, RoutedEventArgs e)
    {
        if (Vm == null) return;
        var nc = Vm.BuildNc();
        if (nc == null) return;

        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;

        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = Vm.SuggestedFileName(),
            DefaultExtension = "nc",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("LED NC 파일") { Patterns = new[] { "*.nc" } }
            }
        });

        if (file?.TryGetLocalPath() is string path)
        {
            File.WriteAllText(path, nc, new UTF8Encoding(false));
            Vm.ReportSaved(path);
        }
    }
}
