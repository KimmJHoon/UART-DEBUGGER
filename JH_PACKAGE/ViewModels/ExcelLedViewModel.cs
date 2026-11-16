using System;
using System.Collections.ObjectModel;
using JH_PACKAGE.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace JH_PACKAGE.ViewModels;

/// <summary>
/// 탭 2: Excel(색상표) → LED NC 변환. 시트명은 드롭다운에서 선택(타이핑 제거).
/// 파일 열기/저장 대화상자는 뷰 코드비하인드에서 처리하고 여기로 경로를 넘긴다.
/// </summary>
public partial class ExcelLedViewModel : ViewModelBase
{
    private readonly ExcelLedConverter _converter = new();

    public ObservableCollection<string> SheetNames { get; } = new();

    [ObservableProperty] private string? _excelPath;
    [ObservableProperty] private string? _selectedSheet;
    [ObservableProperty] private string _status = "Excel 파일을 선택하세요";

    public bool CanConvert => !string.IsNullOrEmpty(ExcelPath) && !string.IsNullOrEmpty(SelectedSheet);

    partial void OnExcelPathChanged(string? value) => OnPropertyChanged(nameof(CanConvert));
    partial void OnSelectedSheetChanged(string? value) => OnPropertyChanged(nameof(CanConvert));

    public string? FileNameOnly =>
        string.IsNullOrEmpty(ExcelPath) ? null : System.IO.Path.GetFileName(ExcelPath);

    /// <summary>파일 선택 후 호출: 워크북을 열어 시트 목록을 채운다.</summary>
    public void LoadWorkbook(string path)
    {
        try
        {
            var names = _converter.GetSheetNames(path);
            SheetNames.Clear();
            foreach (var n in names) SheetNames.Add(n);

            ExcelPath = path;
            OnPropertyChanged(nameof(FileNameOnly));
            SelectedSheet = SheetNames.Count > 0 ? SheetNames[0] : null;
            Status = $"시트 {SheetNames.Count}개 — 변환할 시트를 고르세요";
        }
        catch (Exception ex)
        {
            SheetNames.Clear();
            ExcelPath = null;
            Status = $"Excel 열기 실패: {ex.Message}";
        }
    }

    /// <summary>선택 시트를 변환해 NC 텍스트를 반환. 실패 시 null.</summary>
    public string? BuildNc()
    {
        if (!CanConvert) return null;
        try
        {
            var nc = _converter.Convert(ExcelPath!, SelectedSheet!);
            return nc;
        }
        catch (Exception ex)
        {
            Status = $"변환 실패: {ex.Message}";
            return null;
        }
    }

    public string SuggestedFileName() =>
        _converter.DefaultFileName(SelectedSheet ?? "SHEET");

    public void ReportSaved(string path) => Status = $"저장 완료: {path}";
}
