using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace JH_PACKAGE.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public ConsoleViewModel Console { get; } = new();
    public ExcelLedViewModel ExcelLed { get; } = new();
    public PackagerViewModel Packager { get; } = new();

    [ObservableProperty] private ViewModelBase _current;
    [ObservableProperty] private int _selectedIndex;

    public MainWindowViewModel()
    {
        _current = Console;
    }

    partial void OnSelectedIndexChanged(int value)
    {
        Current = value switch
        {
            0 => Console,
            1 => ExcelLed,
            2 => Packager,
            _ => Console
        };
    }

    [RelayCommand]
    private void Select(string index)
    {
        if (int.TryParse(index, out int i))
            SelectedIndex = i;
    }
}
