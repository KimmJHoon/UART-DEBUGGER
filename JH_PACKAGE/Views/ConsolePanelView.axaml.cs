using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using JH_PACKAGE.Services;
using JH_PACKAGE.ViewModels;

namespace JH_PACKAGE.Views;

public partial class ConsolePanelView : UserControl
{
    private const string CursorGlyph = "▏";

    private ConsolePanelViewModel? _vm;
    private bool _scrollQueued;   // 같은 틱의 여러 갱신을 한 번의 스크롤로 합침

    public ConsolePanelView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        AddHandler(KeyDownEvent, OnTermKeyDown, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTermTextInput, RoutingStrategies.Tunnel);
        LogList.PointerPressed += (_, _) => LogList.Focus();
        LogList.Loaded += (_, _) => QueueScrollToBottom();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm != null)
        {
            _vm.Lines.CollectionChanged -= OnLinesChanged;
            _vm.Changed -= OnVmChanged;
            _vm.PropertyChanged -= OnVmPropertyChanged;
        }

        _vm = DataContext as ConsolePanelViewModel;

        if (_vm != null)
        {
            _vm.Lines.CollectionChanged += OnLinesChanged;
            _vm.Changed += OnVmChanged;
            _vm.PropertyChanged += OnVmPropertyChanged;
        }
        QueueScrollToBottom();
    }

    // 새 줄이 붙거나(CollectionChanged), 현재 줄이 바뀌면(Changed) 항상 맨 아래로.
    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e) => QueueScrollToBottom();
    private void OnVmChanged(object? sender, EventArgs e) => QueueScrollToBottom();

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConsolePanelViewModel.InputMode)
            && _vm?.InputMode != ConsoleInputMode.None)
        {
            LogList.Focus();
            QueueScrollToBottom();
        }
    }

    // ---------- 자동 스크롤 (항상 최신으로) ----------
    private void QueueScrollToBottom()
    {
        if (_scrollQueued) return;
        _scrollQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _scrollQueued = false;
            if (_vm != null && _vm.Lines.Count > 0)
                LogList.ScrollIntoView(_vm.Lines[^1]);
        }, DispatcherPriority.Background);
    }

    // ---------- 입력 ----------
    private async void OnTermKeyDown(object? sender, KeyEventArgs e)
    {
        if (_vm == null) return;
        var mode = _vm.InputMode;
        if (mode == ConsoleInputMode.None) return;

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (ctrl && shift && e.Key == Key.C) { await CopySelectionAsync(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.V)
        {
            var text = await GetClipboardAsync();
            if (!string.IsNullOrEmpty(text))
            {
                if (mode == ConsoleInputMode.Raw) _vm.SendRaw(text);
                else _vm.LineType(text);
            }
            e.Handled = true;
            return;
        }

        if (mode == ConsoleInputMode.Line)
        {
            switch (e.Key)
            {
                case Key.Return: _vm.LineEnter(); e.Handled = true; break;
                case Key.Back: _vm.LineBackspace(); e.Handled = true; break;
                // 리스트 항목 이동만 막고, 문자 키는 TextInput으로 흘려보낸다(로컬 에코).
                case Key.Up: case Key.Down: case Key.Left: case Key.Right:
                case Key.PageUp: case Key.PageDown: case Key.Home: case Key.End:
                    e.Handled = true; break;
            }
            return;
        }

        // ---- Raw (SSH 연결): 키를 그대로 서버로 ----
        string? seq = e.Key switch
        {
            Key.Return => "\r",
            Key.Back => "",
            Key.Tab => "\t",
            Key.Escape => "",
            Key.Up => "[A",
            Key.Down => "[B",
            Key.Right => "[C",
            Key.Left => "[D",
            Key.Home => "[H",
            Key.End => "[F",
            Key.PageUp => "[5~",
            Key.PageDown => "[6~",
            Key.Delete => "[3~",
            Key.Insert => "[2~",
            _ => null
        };
        if (seq != null) { _vm.SendRaw(seq); e.Handled = true; return; }

        if (ctrl && !shift && e.Key >= Key.A && e.Key <= Key.Z)
        {
            byte code = (byte)(e.Key - Key.A + 1); // Ctrl+C=0x03 …
            _vm.SendRawBytes(new[] { code });
            e.Handled = true;
        }
    }

    private void OnTermTextInput(object? sender, TextInputEventArgs e)
    {
        if (_vm == null || string.IsNullOrEmpty(e.Text)) return;
        switch (_vm.InputMode)
        {
            case ConsoleInputMode.Raw:
                _vm.SendRaw(e.Text);
                e.Handled = true;
                break;
            case ConsoleInputMode.Line:
                _vm.LineType(e.Text);
                e.Handled = true;
                break;
        }
    }

    private async Task CopySelectionAsync()
    {
        var items = LogList.SelectedItems;
        if (items == null || items.Count == 0) return;
        var sb = new StringBuilder();
        foreach (var it in items)
            if (it is TerminalLine line)
                sb.AppendLine(line.Text.Replace(CursorGlyph, string.Empty));
        var text = sb.ToString().TrimEnd('\r', '\n');
        if (string.IsNullOrEmpty(text)) return;
        var cb = TopLevel.GetTopLevel(this)?.Clipboard;
        if (cb != null) await cb.SetTextAsync(text);
    }

    private async Task<string?> GetClipboardAsync()
    {
        var cb = TopLevel.GetTopLevel(this)?.Clipboard;
        return cb == null ? null : await cb.GetTextAsync();
    }

    private void OnSavedHostClick(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is Models.SshHost host)
            _vm?.UseHost(host);
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (_vm == null) return;
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;

        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "serial_chat_log.txt",
            DefaultExtension = "txt",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("텍스트 파일") { Patterns = new[] { "*.txt" } }
            }
        });

        if (file?.TryGetLocalPath() is string path)
            _vm.SaveLogToFile(path);
    }
}
