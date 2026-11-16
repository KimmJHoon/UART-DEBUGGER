using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JH_PACKAGE.Models;
using JH_PACKAGE.Services;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace JH_PACKAGE.ViewModels;

public enum ConsoleInputMode { None, Line, Raw }

/// <summary>
/// 콘솔 1개. Serial 또는 SSH. 출력은 TerminalBuffer가 제어코드를 실제 적용해 표시.
/// 입력은 로그창에서 직접: 로그인/시리얼=Line(앱이 라인편집), SSH연결=Raw(서버가 편집).
/// </summary>
public partial class ConsolePanelViewModel : ViewModelBase, IDisposable
{
    private enum Phase { None, Username, Password }

    private readonly TerminalBuffer _buf = new(1000000);
    private readonly StringBuilder _lineBuf = new();   // Line 모드에서 입력 중인 줄

    private SerialPort? _serialPort;
    private SshClient? _sshClient;
    private ShellStream? _shell;

    private Phase _phase = Phase.None;
    private string _pendingUser = string.Empty;

    /// <summary>화면 내용이 바뀜(뷰가 렌더).</summary>
    public event EventHandler? Changed;

    public ConsolePanelViewModel(string title)
    {
        Title = title;
        RefreshPorts();
        SavedHosts.CollectionChanged += OnSavedHostsChanged;
    }

    public ConsolePanelViewModel() : this("Console") { }

    [ObservableProperty] private string _title;

    [ObservableProperty] private bool _isSsh;
    public bool IsSerial => !IsSsh;
    partial void OnIsSshChanged(bool value)
    {
        OnPropertyChanged(nameof(IsSerial));
        Status = IsSsh ? "SSH — IP 입력 후 연결" : "연결 안 됨";
        RefreshHostPicker();
    }

    public ObservableCollection<string> Ports { get; } = new();
    public int[] BaudRates { get; } = { 9600, 19200, 38400, 57600, 115200 };
    [ObservableProperty] private string? _selectedPort;
    [ObservableProperty] private int _selectedBaud = 115200;

    [ObservableProperty] private string _host = string.Empty;
    [ObservableProperty] private string _sshPort = "22";

    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private string _status = "연결 안 됨";

    [ObservableProperty] private ConsoleInputMode _inputMode = ConsoleInputMode.None;
    [ObservableProperty] private bool _maskInput;
    public bool CanChangeMode => InputMode == ConsoleInputMode.None;

    public string ConnectLabel => IsConnected || _phase != Phase.None ? "연결 해제" : "연결";
    partial void OnIsConnectedChanged(bool value)
    {
        OnPropertyChanged(nameof(ConnectLabel));
        RefreshHostPicker();
    }

    // ---------- 저장된 SSH 접속 ----------
    public ObservableCollection<SshHost> SavedHosts => SshHostStore.Hosts;
    public bool HasSavedHosts => SavedHosts.Count > 0;

    /// <summary>SSH 모드에서 아직 아무것도 안 찍힌 빈 로그창 → 저장된 접속 목록을 대신 보여준다.</summary>
    public bool ShowHostPicker => IsSsh && !IsConnected && _phase == Phase.None && _buf.IsEmpty;

    private bool _pickerShown;
    private void RefreshHostPicker()
    {
        var v = ShowHostPicker;
        if (v == _pickerShown) return;
        _pickerShown = v;
        OnPropertyChanged(nameof(ShowHostPicker));
    }

    private void OnSavedHostsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => OnPropertyChanged(nameof(HasSavedHosts));

    public void UseHost(SshHost? host)
    {
        if (host == null) return;
        IsSsh = true;
        Host = host.Host;
        SshPort = string.IsNullOrWhiteSpace(host.Port) ? "22" : host.Port;
        Status = $"{host.Display} 선택됨 — [연결]을 누르세요";
    }

    // ---------- 화면 ----------
    /// <summary>로그 줄 목록(가상화 리스트에 바인딩).</summary>
    public ObservableCollection<TerminalLine> Lines => _buf.Lines;

    private const string CursorGlyph = "▏";

    private void Emit(string text)
    {
        _buf.Write(text);
        RefreshHostPicker();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    partial void OnInputModeChanged(ConsoleInputMode value)
    {
        OnPropertyChanged(nameof(CanChangeMode));
        _buf.CursorGlyph = value != ConsoleInputMode.None ? CursorGlyph : null;
    }

    [RelayCommand]
    private void Clear()
    {
        _buf.Clear();
        _lineBuf.Clear();
        RefreshHostPicker();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SaveLogToFile(string path)
    {
        File.WriteAllText(path, _buf.PlainText, new UTF8Encoding(false));
        Clear();
    }

    // ---------- 포트 / 연결 ----------
    [RelayCommand]
    private void RefreshPorts()
    {
        var current = SelectedPort;
        Ports.Clear();
        foreach (var p in SerialPort.GetPortNames())
            Ports.Add(p);
        if (current != null && Ports.Contains(current))
            SelectedPort = current;
        else if (Ports.Count > 0 && SelectedPort == null)
            SelectedPort = Ports[0];
    }

    [RelayCommand]
    private void ToggleConnect()
    {
        if (IsConnected || _phase != Phase.None) { Disconnect(); return; }
        if (IsSsh) BeginSshLogin();
        else ConnectSerial();
    }

    private void ConnectSerial()
    {
        if (string.IsNullOrWhiteSpace(SelectedPort))
        {
            Status = "COM 포트를 선택하세요";
            return;
        }
        try
        {
            _serialPort = new SerialPort
            {
                PortName = SelectedPort,
                BaudRate = SelectedBaud,
                ReadBufferSize = 1048576,
                WriteBufferSize = 1048576,
                ReceivedBytesThreshold = 1
            };
            _serialPort.DataReceived += OnSerialData;
            _serialPort.Open();
            IsConnected = true;
            InputMode = ConsoleInputMode.Line;
            MaskInput = false;
            Status = $"{SelectedPort} @ {SelectedBaud} 연결됨";
        }
        catch (Exception ex)
        {
            Status = $"연결 실패: {ex.Message}";
            _serialPort?.Dispose();
            _serialPort = null;
        }
    }

    private void OnSerialData(object? sender, SerialDataReceivedEventArgs e)
    {
        if (_serialPort == null) return;
        string incoming;
        try { incoming = _serialPort.ReadExisting(); }
        catch { return; }
        Feed(incoming);
    }

    private void BeginSshLogin()
    {
        var raw = Host?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            Status = "IP 주소를 입력하세요";
            return;
        }

        InputMode = ConsoleInputMode.Line;
        _lineBuf.Clear();
        var at = raw.LastIndexOf('@');
        if (at > 0)
        {
            _pendingUser = raw.Substring(0, at);
            _phase = Phase.Password;
            MaskInput = true;
            Emit($"login as: {_pendingUser}\npassword: ");
            Status = "SSH 로그인 — 비밀번호 입력";
        }
        else
        {
            _phase = Phase.Username;
            MaskInput = false;
            Emit("login as: ");
            Status = "SSH 로그인 — 사용자명 입력";
        }
        OnPropertyChanged(nameof(ConnectLabel));
    }

    // ---------- Line 모드 입력(로그창에서 직접) ----------
    public void LineType(string s)
    {
        if (InputMode != ConsoleInputMode.Line || string.IsNullOrEmpty(s)) return;
        _lineBuf.Append(s);
        Emit(MaskInput ? new string('●', s.Length) : s);
    }

    public void LineBackspace()
    {
        if (InputMode != ConsoleInputMode.Line || _lineBuf.Length == 0) return;
        _lineBuf.Length--;
        Emit("\b \b");   // 버퍼가 실제로 지움
    }

    public void LineEnter()
    {
        if (InputMode != ConsoleInputMode.Line) return;
        var text = _lineBuf.ToString();
        _lineBuf.Clear();
        Emit("\n");
        SubmitLine(text);
    }

    private void SubmitLine(string line)
    {
        if (_phase == Phase.Username)
        {
            _pendingUser = line;
            _phase = Phase.Password;
            MaskInput = true;
            Emit("password: ");
            return;
        }
        if (_phase == Phase.Password)
        {
            _ = HandlePasswordAndConnectAsync(line);
            return;
        }
        if (IsConnected && IsSerial)
            _ = SerialWriteAsync(line + "\r\n");
    }

    private async Task HandlePasswordAndConnectAsync(string password)
    {
        var user = _pendingUser;
        var raw = (Host ?? string.Empty).Trim();
        var at = raw.LastIndexOf('@');
        var host = at > 0 ? raw.Substring(at + 1) : raw;
        var port = int.TryParse(SshPort, out var p) ? p : 22;
        _phase = Phase.None;
        MaskInput = false;
        InputMode = ConsoleInputMode.None;
        Status = $"{host}:{port} 접속 중...";

        var (ok, error) = await Task.Run(() =>
        {
            try
            {
                var client = new SshClient(host, port, user, password);
                client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(10);
                client.Connect();

                // 원격 tty 설정을 명시: 지우기=DEL(127), 인터럽트=Ctrl+C(3), 에코 on
                var modes = new Dictionary<TerminalModes, uint>
                {
                    { TerminalModes.ECHO,   1 },
                    { TerminalModes.ICANON, 1 },
                    { TerminalModes.ISIG,   1 },
                    { TerminalModes.IEXTEN, 1 },
                    { TerminalModes.ICRNL,  1 },
                    { TerminalModes.OPOST,  1 },
                    { TerminalModes.ONLCR,  1 },
                    { TerminalModes.VERASE, 127 },
                    { TerminalModes.VINTR,  3 },
                    { TerminalModes.VEOF,   4 },
                    { TerminalModes.VKILL,  21 },
                };
                var shell = client.CreateShellStream("xterm-256color", 120, 40, 800, 600, 4096, modes);
                shell.DataReceived += OnShellData;
                _sshClient = client;
                _shell = shell;
                return (true, (string?)null);
            }
            catch (Exception ex)
            {
                return (false, (string?)ex.Message);
            }
        });

        if (ok)
        {
            IsConnected = true;
            InputMode = ConsoleInputMode.Raw;
            Status = $"{host}:{port} SSH 연결됨";
        }
        else
        {
            Status = $"SSH 실패: {error}";
            Emit($"[SSH 실패] {error}\n");
            CleanupSsh();
            InputMode = ConsoleInputMode.None;
        }
        OnPropertyChanged(nameof(ConnectLabel));
    }

    private void OnShellData(object? sender, ShellDataEventArgs e)
        => Feed(Encoding.UTF8.GetString(e.Data));

    private void Feed(string incoming)
        => Dispatcher.UIThread.Post(() => Emit(incoming));

    // ---------- Raw 전송 ----------
    public void SendRaw(string s)
    {
        if (!IsConnected || string.IsNullOrEmpty(s)) return;
        try
        {
            if (IsSsh) { _shell?.Write(s); _shell?.Flush(); }
            else if (_serialPort is { IsOpen: true }) _serialPort.Write(s);
        }
        catch (Exception ex) { Status = $"송신 실패: {ex.Message}"; }
    }

    public void SendRawBytes(byte[] bytes)
    {
        if (!IsConnected || bytes.Length == 0) return;
        try
        {
            if (IsSsh) { _shell?.Write(bytes, 0, bytes.Length); _shell?.Flush(); }
            else if (_serialPort is { IsOpen: true }) _serialPort.Write(bytes, 0, bytes.Length);
        }
        catch (Exception ex) { Status = $"송신 실패: {ex.Message}"; }
    }

    private async Task SerialWriteAsync(string cmd)
    {
        try
        {
            foreach (char c in cmd)
            {
                _serialPort!.Write(c.ToString());
                await Task.Delay(2); // 보드 페이싱 (원본 유지)
            }
        }
        catch (Exception ex) { Status = $"송신 실패: {ex.Message}"; }
    }

    // ---------- 해제 ----------
    private void Disconnect()
    {
        if (IsSsh) CleanupSsh();
        else CleanupSerial();
        _phase = Phase.None;
        MaskInput = false;
        _lineBuf.Clear();
        IsConnected = false;
        InputMode = ConsoleInputMode.None;
        Status = IsSsh ? "SSH — IP 입력 후 연결" : "연결 안 됨";
        RefreshHostPicker();
        OnPropertyChanged(nameof(ConnectLabel));
    }

    private void CleanupSerial()
    {
        try
        {
            if (_serialPort != null)
            {
                _serialPort.DataReceived -= OnSerialData;
                if (_serialPort.IsOpen) _serialPort.Close();
                _serialPort.Dispose();
            }
        }
        catch { }
        finally { _serialPort = null; }
    }

    private void CleanupSsh()
    {
        try { if (_shell != null) { _shell.DataReceived -= OnShellData; _shell.Dispose(); } }
        catch { }
        try
        {
            if (_sshClient != null)
            {
                if (_sshClient.IsConnected) _sshClient.Disconnect();
                _sshClient.Dispose();
            }
        }
        catch { }
        finally { _shell = null; _sshClient = null; }
    }

    public void Dispose()
    {
        SavedHosts.CollectionChanged -= OnSavedHostsChanged;
        CleanupSerial();
        CleanupSsh();
    }
}
