using CommunityToolkit.Mvvm.ComponentModel;

namespace JH_PACKAGE.Models;

/// <summary>탭 3 패키저의 슬롯 1개 (LED nc 파일 1개).</summary>
public partial class PackagerSlot : ObservableObject
{
    [ObservableProperty] private int _index;
    [ObservableProperty] private string _fileDisplay = "(파일을 선택하세요)";
    [ObservableProperty] private bool _isError;

    public string? FilePath { get; set; }
    public byte[]? CompressedData { get; set; }
    public string? BaseName { get; set; }

    public string NumberLabel => $"{Index}번";

    partial void OnIndexChanged(int value) => OnPropertyChanged(nameof(NumberLabel));
}
