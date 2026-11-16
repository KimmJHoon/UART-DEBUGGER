using System.ComponentModel;

namespace JH_PACKAGE.Services;

/// <summary>로그 한 줄. 텍스트가 바뀌면 그 줄에 해당하는 TextBlock만 다시 그려진다.</summary>
public sealed class TerminalLine : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs TextArgs = new(nameof(Text));

    private string _text;

    public TerminalLine(string text = "") => _text = text;

    public string Text
    {
        get => _text;
        set
        {
            if (_text == value) return;
            _text = value;
            PropertyChanged?.Invoke(this, TextArgs);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
