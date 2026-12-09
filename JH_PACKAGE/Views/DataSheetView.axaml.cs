using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using JH_PACKAGE.Models;
using JH_PACKAGE.ViewModels;

namespace JH_PACKAGE.Views;

public partial class DataSheetView : UserControl
{
    private const double MaxCellWidth = 460;

    private DataSheetViewModel? _vm;

    public DataSheetView()
    {
        InitializeComponent();
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm != null) _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm = DataContext as DataSheetViewModel;
        if (_vm != null) _vm.PropertyChanged += OnVmPropertyChanged;
        RenderTable(_vm?.SelectedSheet);
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DataSheetViewModel.SelectedSheet))
            RenderTable(_vm?.SelectedSheet);
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        if (_vm == null) return;
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("PDF 파일") { Patterns = new[] { "*.pdf" } }
            }
        });

        if (files.Count > 0 && files[0].TryGetLocalPath() is string path)
            await _vm.SummarizeAsync(path);
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (_vm == null || !_vm.HasResult) return;
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;

        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = _vm.SuggestedFileName(),
            DefaultExtension = "xlsx",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Excel 파일") { Patterns = new[] { "*.xlsx" } }
            }
        });

        if (file?.TryGetLocalPath() is string path)
            _vm.Save(path);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = _vm is { IsBusy: false } && e.Data.Contains(DataFormats.Files)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (_vm == null || _vm.IsBusy) return;
        var path = e.Data.GetFiles()?.FirstOrDefault()?.TryGetLocalPath();
        if (path != null)
            await _vm.SummarizeAsync(path);
    }

    private void RenderTable(DataSheetTable? table)
    {
        TableHost.Children.Clear();
        TableHost.ColumnDefinitions.Clear();
        TableHost.RowDefinitions.Clear();
        if (table == null) return;

        int cols = Math.Max(table.Columns.Count, table.Rows.Count == 0 ? 0 : table.Rows.Max(r => r.Count));
        for (int c = 0; c < cols; c++)
            TableHost.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        for (int r = 0; r <= table.Rows.Count; r++)
            TableHost.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        var hairline = Brush("Hairline", "#e0e0e0");
        var headerBg = Brush("CanvasParchment", "#f5f5f7");
        var ink = Brush("Ink", "#1d1d1f");

        for (int c = 0; c < cols; c++)
            AddCell(0, c, c < table.Columns.Count ? table.Columns[c] : "", true);

        for (int r = 0; r < table.Rows.Count; r++)
            for (int c = 0; c < cols; c++)
                AddCell(r + 1, c, c < table.Rows[r].Count ? table.Rows[r][c] : "", false);

        void AddCell(int row, int col, string text, bool header)
        {
            var cell = new Border
            {
                BorderBrush = hairline,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Padding = new Thickness(12, 7),
                Background = header ? headerBg : null,
                Child = new SelectableTextBlock
                {
                    Text = text,
                    FontSize = 13,
                    Foreground = ink,
                    FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = MaxCellWidth
                }
            };
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            TableHost.Children.Add(cell);
        }
    }

    private IBrush Brush(string key, string fallback) =>
        this.TryFindResource(key, out var res) && res is IBrush b
            ? b
            : new SolidColorBrush(Color.Parse(fallback));
}
