using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace JH_PACKAGE.ViewModels;

/// <summary>
/// 탭 1: 콘솔 패널 1~4개. + 버튼으로 추가, 각 패널 Serial/SSH 토글.
/// </summary>
public partial class ConsoleViewModel : ViewModelBase
{
    private const int MaxPanels = 4;

    public ObservableCollection<ConsolePanelViewModel> Panels { get; } = new();

    [ObservableProperty] private int _columns = 1;
    [ObservableProperty] private string _addLabel = "+ 콘솔 추가";

    public ConsoleViewModel()
    {
        Panels.Add(new ConsolePanelViewModel("Console 1"));
        Recompute();
    }

    public bool CanAdd => Panels.Count < MaxPanels;

    [RelayCommand]
    private void AddPanel()
    {
        if (Panels.Count >= MaxPanels) return;
        Panels.Add(new ConsolePanelViewModel($"Console {Panels.Count + 1}"));
        Recompute();
    }

    [RelayCommand]
    private void RemovePanel(ConsolePanelViewModel? panel)
    {
        if (panel == null) return;
        if (Panels.Count <= 1) return; // 최소 1개
        panel.Dispose();
        Panels.Remove(panel);
        for (int i = 0; i < Panels.Count; i++)
            Panels[i].Title = $"Console {i + 1}";
        Recompute();
    }

    private void Recompute()
    {
        Columns = Panels.Count <= 1 ? 1 : 2;
        AddLabel = Panels.Count >= MaxPanels ? "최대 4개" : "+ 콘솔 추가";
        OnPropertyChanged(nameof(CanAdd));
    }
}
