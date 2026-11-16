using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using JH_PACKAGE.Models;
using JH_PACKAGE.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace JH_PACKAGE.ViewModels;

/// <summary>
/// 탭 3: LED nc 파일들을 LEDB 압축 → LEDM 플래시 이미지(.bin)로 패키징.
/// LED_BIN_PACKAGER의 로직을 그대로 사용, UI만 재작성.
/// </summary>
public partial class PackagerViewModel : ViewModelBase
{
    private const int MaxSlots = 20;
    private const uint HeaderSize = 1024;      // LEDM 메타데이터 헤더
    private const long FlashLimit = 1024 * 1024; // 1MB

    private readonly LedParser _parser = new();
    private readonly BinaryEncoder _encoder = new();

    public ObservableCollection<PackagerSlot> Slots { get; } = new();

    [ObservableProperty] private string _totalSizeText = "총 용량: 0.00 KB / 1024 KB";
    [ObservableProperty] private bool _isOverLimit;
    [ObservableProperty] private string _addLabel = "+ 추가";

    public PackagerViewModel()
    {
        AddSlot();
    }

    public bool CanAdd => Slots.Count < MaxSlots;

    [RelayCommand]
    private void AddSlot()
    {
        if (Slots.Count >= MaxSlots) return;
        Slots.Add(new PackagerSlot { Index = Slots.Count + 1 });
        Renumber();
        UpdateTotalSize();
    }

    [RelayCommand]
    private void RemoveSlot(PackagerSlot? slot)
    {
        if (slot == null) return;
        if (Slots.Count <= 1) return; // 최소 1개
        Slots.Remove(slot);
        Renumber();
        UpdateTotalSize();
    }

    /// <summary>슬롯에 파일 지정 후 즉시 파싱+압축 (뷰 코드비하인드에서 경로 전달).</summary>
    public void LoadSlotFile(PackagerSlot slot, string path)
    {
        try
        {
            var commands = _parser.ParseFile(path);
            if (commands.Count == 0)
            {
                slot.CompressedData = null;
                slot.IsError = true;
                slot.FileDisplay = "(파싱 실패: 명령어 없음)";
            }
            else
            {
                var data = _encoder.EncodeToBytes(commands);
                slot.CompressedData = data;
                slot.FilePath = path;
                slot.BaseName = Path.GetFileNameWithoutExtension(path);
                slot.IsError = false;
                slot.FileDisplay = $"{Path.GetFileName(path)} ({data.Length / 1024.0:F1} KB)";
            }
        }
        catch (Exception ex)
        {
            slot.CompressedData = null;
            slot.IsError = true;
            slot.FileDisplay = $"(오류: {ex.Message})";
        }
        UpdateTotalSize();
    }

    private void Renumber()
    {
        for (int i = 0; i < Slots.Count; i++)
            Slots[i].Index = i + 1;
        AddLabel = Slots.Count >= MaxSlots ? "최대 20개" : "+ 추가";
        OnPropertyChanged(nameof(CanAdd));
    }

    private void UpdateTotalSize()
    {
        long total = HeaderSize;
        foreach (var s in Slots)
        {
            if (s.CompressedData != null)
            {
                long aligned = (s.CompressedData.Length + 3) & ~3;
                total += aligned;
            }
        }
        IsOverLimit = total > FlashLimit;
        TotalSizeText = $"총 용량: {total / 1024.0:F2} KB / 1024 KB";
    }

    /// <summary>슬롯 → 파일 딕셔너리 (01_이름.bin 형식).</summary>
    private Dictionary<string, byte[]> BuildFileDict()
    {
        var dict = new Dictionary<string, byte[]>();
        int i = 0;
        foreach (var s in Slots)
        {
            if (s.CompressedData == null) continue;
            var name = $"{(i + 1):D2}_{s.BaseName}.bin";
            dict[name] = s.CompressedData;
            i++;
        }
        return dict;
    }

    /// <summary>플래시 이미지 생성. 파일 없거나 1MB 초과 시 null + 사유.</summary>
    public byte[]? BuildPackage(out string? error)
    {
        error = null;
        var files = BuildFileDict();
        if (files.Count == 0)
        {
            error = "추가된 LED 파일이 없습니다";
            return null;
        }
        var image = LedBarPackage.CreatePackage(files);
        if (image.Length > FlashLimit)
        {
            error = $"1MB 초과: {image.Length / 1024.0:F2} KB";
            return null;
        }
        return image;
    }

    public bool HasAnyFile()
    {
        foreach (var s in Slots)
            if (s.CompressedData != null) return true;
        return false;
    }
}
