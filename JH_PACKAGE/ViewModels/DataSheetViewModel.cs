using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JH_PACKAGE.Models;
using JH_PACKAGE.Services;

namespace JH_PACKAGE.ViewModels;

/// <summary>
/// 탭 4: 데이터시트 PDF → 정리 표 미리보기 → Excel 저장 또는 지우기.
/// 파일 선택/저장 대화상자와 표 그리기는 뷰 코드비하인드에서 처리한다.
/// </summary>
public partial class DataSheetViewModel : ViewModelBase
{
    private readonly DataSheetSummarizer _summarizer = new();
    private CancellationTokenSource? _cts;

    public ObservableCollection<DataSheetTable> Sheets { get; } = new();

    [ObservableProperty] private string _status = "데이터시트 PDF를 선택하거나 여기에 끌어다 놓으세요";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private DataSheetResult? _result;
    [ObservableProperty] private DataSheetTable? _selectedSheet;
    [ObservableProperty] private string? _pdfPath;

    public bool HasResult => Result != null;
    public bool IsIdle => !IsBusy && Result == null;
    public string? PartName => Result?.PartName;
    public string? Summary => Result?.Summary;

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsIdle));

    partial void OnResultChanged(DataSheetResult? value)
    {
        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(PartName));
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>PDF를 보내 정리 결과를 받아 미리보기에 올린다.</summary>
    public async Task SummarizeAsync(string path)
    {
        if (IsBusy) return;
        if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            Status = "PDF 파일만 넣을 수 있습니다";
            return;
        }

        Clear();
        PdfPath = path;
        IsBusy = true;
        string name = Path.GetFileName(path);
        Status = $"{name} 전송 중…";

        _cts = new CancellationTokenSource();
        var progress = new Progress<int>(chars => Status = $"{name} 정리 중… ({chars:N0}자 수신)");

        try
        {
            var result = await Task.Run(() => _summarizer.SummarizeAsync(path, progress, _cts.Token));

            foreach (var s in result.Sheets) Sheets.Add(s);
            Result = result;
            SelectedSheet = Sheets.FirstOrDefault();
            Status = $"정리 완료: 시트 {Sheets.Count}개. 저장하거나 지우세요";
        }
        catch (OperationCanceledException)
        {
            Status = "취소했습니다";
        }
        catch (Exception ex)
        {
            Status = $"실패: {ex.Message}";
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    [RelayCommand]
    private void Discard()
    {
        Clear();
        Status = "지웠습니다. 다른 PDF를 선택하세요";
    }

    private void Clear()
    {
        SelectedSheet = null;
        Sheets.Clear();
        Result = null;
        PdfPath = null;
    }

    public string SuggestedFileName()
    {
        string baseName = string.IsNullOrWhiteSpace(Result?.PartName)
            ? Path.GetFileNameWithoutExtension(PdfPath ?? "datasheet")
            : Result!.PartName;
        foreach (char ch in Path.GetInvalidFileNameChars()) baseName = baseName.Replace(ch, '_');
        return baseName + "_정리.xlsx";
    }

    /// <summary>현재 결과를 xlsx로 저장. 성공 여부를 반환.</summary>
    public bool Save(string path)
    {
        if (Result == null) return false;
        try
        {
            DataSheetExcelWriter.Save(Result, path);
            Status = $"저장 완료: {path}";
            return true;
        }
        catch (Exception ex)
        {
            Status = $"저장 실패: {ex.Message}";
            return false;
        }
    }
}
