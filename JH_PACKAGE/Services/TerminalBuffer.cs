using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;

namespace JH_PACKAGE.Services;

/// <summary>
/// 터미널 화면 버퍼. 제어코드를 "버리는" 게 아니라 실제로 적용한다.
/// 백스페이스(\b), CR(\r), 줄지우기(CSI K), 커서이동(CSI A/B/C/D/G),
/// 문자삭제(CSI P), 화면지우기(CSI J) 처리 → 셸의 라인 편집이 그대로 보임.
/// 색상(CSI m)·창제목(OSC) 등 표시에 불필요한 건 무시.
///
/// 표시는 한 줄 = <see cref="TerminalLine"/> 하나로 <see cref="Lines"/>에 담는다.
/// 뷰는 이 컬렉션을 가상화 리스트로 바인딩해 보이는 줄만 그린다 → 로그가 아무리
/// 쌓여도 줄 추가/수정은 O(1). (전체를 한 덩어리 문자열로 매 프레임 다시 그리면
/// 줄 수에 비례해 느려져 뚝뚝 끊긴다.)
/// </summary>
public class TerminalBuffer
{
    private const char ESC = '\u001b';
    private const char BEL = '\u0007';

    private readonly List<StringBuilder> _lines = new();
    private readonly HashSet<int> _dirty = new();
    private readonly int _maxLines;
    private int _row, _col;
    private int _lastGlyphRow;

    private enum St { Normal, Esc, Csi, Osc }
    private St _st = St.Normal;
    private readonly StringBuilder _param = new();

    /// <summary>뷰에 바인딩하는 줄 목록. UI 스레드에서만 접근한다.</summary>
    public ObservableCollection<TerminalLine> Lines { get; } = new();

    public TerminalBuffer(int maxLines = 2000)
    {
        _maxLines = maxLines;
        _lines.Add(new StringBuilder());
        Lines.Add(new TerminalLine());
    }

    /// <summary>커서 글리프(예 "▏"). null이면 커서 없음. 바뀌면 해당 줄만 즉시 갱신.</summary>
    private string? _cursorGlyph;
    public string? CursorGlyph
    {
        get => _cursorGlyph;
        set
        {
            if (_cursorGlyph == value) return;
            _cursorGlyph = value;
            SetLine(_lastGlyphRow);
            SetLine(_row);
            _lastGlyphRow = _row;
        }
    }

    public void Clear()
    {
        _lines.Clear();
        _lines.Add(new StringBuilder());
        Lines.Clear();
        Lines.Add(new TerminalLine());
        _dirty.Clear();
        _row = 0;
        _col = 0;
        _lastGlyphRow = 0;
        _st = St.Normal;
        _param.Clear();
    }

    public void Write(string s)
    {
        foreach (var ch in s) WriteChar(ch);
        Flush();
        TrimScrollback();
    }

    private void WriteChar(char ch)
    {
        switch (_st)
        {
            case St.Normal:
                if (ch == ESC) { _st = St.Esc; return; }
                if (ch == '\r') { _col = 0; return; }
                if (ch == '\n') { NewLine(); return; }
                if (ch == '\b') { if (_col > 0) _col--; return; }
                if (ch == '\t') { int stop = ((_col / 8) + 1) * 8; while (_col < stop) Put(' '); return; }
                if (ch < ' ' || ch == '\u007f') return;   // 그 외 제어문자 무시
                Put(ch);
                return;

            case St.Esc:
                if (ch == '[') { _st = St.Csi; _param.Clear(); }
                else if (ch == ']') _st = St.Osc;
                else _st = St.Normal;
                return;

            case St.Csi:
                if (ch >= '@' && ch <= '~') { ApplyCsi(ch); _st = St.Normal; }
                else _param.Append(ch);
                return;

            case St.Osc:
                if (ch == BEL || ch == ESC) _st = St.Normal;
                return;
        }
    }

    private int Param(int index, int def)
    {
        var parts = _param.ToString().TrimStart('?', '>', '=').Split(';');
        if (index < parts.Length && int.TryParse(parts[index], out var v)) return v;
        return def;
    }

    private void ApplyCsi(char final)
    {
        switch (final)
        {
            case 'K': // 줄 지우기
            {
                var line = Cur();
                int mode = Param(0, 0);
                if (mode == 0) { if (_col < line.Length) line.Length = _col; }
                else if (mode == 1) { for (int i = 0; i < Math.Min(_col, line.Length); i++) line[i] = ' '; }
                else line.Length = 0;
                _dirty.Add(_row);
                break;
            }
            case 'J': // 화면 지우기
            {
                int mode = Param(0, 0);
                if (mode >= 2) Clear();
                else
                {
                    var line = Cur();
                    if (_col < line.Length) line.Length = _col;
                    for (int r = _lines.Count - 1; r > _row; r--) RemoveRowAt(r);
                    _dirty.Add(_row);
                }
                break;
            }
            case 'C': _col += Math.Max(1, Param(0, 1)); break;
            case 'D': _col = Math.Max(0, _col - Math.Max(1, Param(0, 1))); break;
            case 'A': _row = Math.Max(0, _row - Math.Max(1, Param(0, 1))); break;
            case 'B':
            {
                int n = Math.Max(1, Param(0, 1));
                for (int i = 0; i < n; i++) { _row++; EnsureRow(); }
                break;
            }
            case 'G': _col = Math.Max(0, Param(0, 1) - 1); break;
            case 'P': // 커서 위치 문자 삭제
            {
                var line = Cur();
                int n = Math.Max(1, Param(0, 1));
                if (_col < line.Length) line.Remove(_col, Math.Min(n, line.Length - _col));
                _dirty.Add(_row);
                break;
            }
            case '@': // 공백 삽입
            {
                var line = Cur();
                int n = Math.Max(1, Param(0, 1));
                PadTo(line, _col);
                line.Insert(_col, new string(' ', n));
                _dirty.Add(_row);
                break;
            }
            default: break; // 'm'(색상), 'h'/'l'(모드) 등은 표시에 영향 없음 → 무시
        }
    }

    private void Put(char ch)
    {
        var line = Cur();
        PadTo(line, _col);
        if (_col < line.Length) line[_col] = ch;
        else line.Append(ch);
        _col++;
        _dirty.Add(_row);
    }

    private void NewLine()
    {
        _row++;
        _col = 0;
        EnsureRow();
    }

    private void EnsureRow()
    {
        while (_lines.Count <= _row)
        {
            _lines.Add(new StringBuilder());
            Lines.Add(new TerminalLine());
        }
    }

    private void RemoveRowAt(int r)
    {
        _lines.RemoveAt(r);
        Lines.RemoveAt(r);
        _dirty.Remove(r);
    }

    private StringBuilder Cur()
    {
        EnsureRow();
        return _lines[_row];
    }

    private static void PadTo(StringBuilder sb, int n)
    {
        while (sb.Length < n) sb.Append(' ');
    }

    private void TrimScrollback()
    {
        while (_lines.Count > _maxLines)
        {
            _lines.RemoveAt(0);
            Lines.RemoveAt(0);
            if (_row > 0) _row--;
            if (_lastGlyphRow > 0) _lastGlyphRow--;
        }
    }

    /// <summary>이번 Write에서 바뀐 줄(과 커서 줄)만 표시 텍스트를 갱신.</summary>
    private void Flush()
    {
        if (_cursorGlyph != null)
        {
            _dirty.Add(_lastGlyphRow);
            _dirty.Add(_row);
            _lastGlyphRow = _row;
        }
        foreach (var i in _dirty) SetLine(i);
        _dirty.Clear();
    }

    private void SetLine(int i)
    {
        if (i >= 0 && i < Lines.Count) Lines[i].Text = Display(i);
    }

    private string Display(int i)
    {
        var line = _lines[i];
        if (_cursorGlyph != null && i == _row)
        {
            var s = line.ToString();
            if (_col >= s.Length)
                return s + new string(' ', _col - s.Length) + _cursorGlyph;
            return s.Substring(0, _col) + _cursorGlyph + s.Substring(_col + 1).TrimEnd(' ');
        }
        return line.ToString().TrimEnd(' ');
    }

    /// <summary>전체 화면 텍스트(저장용). cursorGlyph를 주면 커서 위치에 그려 넣는다.</summary>
    public string Render(string? cursorGlyph)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < _lines.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            if (cursorGlyph != null && i == _row)
            {
                var line = _lines[i].ToString();
                if (_col >= line.Length)
                    sb.Append(line).Append(' ', _col - line.Length).Append(cursorGlyph);
                else
                    sb.Append(line, 0, _col).Append(cursorGlyph)
                      .Append(line.Substring(_col + 1).TrimEnd(' '));
            }
            else sb.Append(_lines[i].ToString().TrimEnd(' '));
        }
        return sb.ToString();
    }

    public string PlainText => Render(null);

    /// <summary>아직 아무것도 출력되지 않은 상태.</summary>
    public bool IsEmpty => _lines.Count == 1 && _lines[0].Length == 0;
}
