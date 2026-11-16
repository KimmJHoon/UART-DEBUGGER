using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace JH_PACKAGE.Models;

/// <summary>저장된 SSH 접속 대상 하나.</summary>
public partial class SshHost : ObservableObject
{
    [ObservableProperty] private string _label = string.Empty;   // 장비 별칭
    [ObservableProperty] private string _host = string.Empty;    // user@IP 또는 IP
    [ObservableProperty] private string _port = "22";

    [JsonIgnore]
    public string Display => string.IsNullOrWhiteSpace(Label) ? Host : Label;

    [JsonIgnore]
    public string Endpoint => $"{Host}:{Port}";

    partial void OnLabelChanged(string value) => OnPropertyChanged(nameof(Display));

    partial void OnHostChanged(string value)
    {
        OnPropertyChanged(nameof(Display));
        OnPropertyChanged(nameof(Endpoint));
    }

    partial void OnPortChanged(string value) => OnPropertyChanged(nameof(Endpoint));
}
