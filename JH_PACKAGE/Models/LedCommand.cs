namespace JH_PACKAGE.Models;

/// <summary>
/// M421 LED 명령어 데이터 구조
/// 예: N0 M421 D4 A1 L1 R173 G246 B141 w1
/// </summary>
public class LedCommand
{
    public int N { get; set; }      // Line number (항상 0)
    public int M { get; set; }      // M code (421, 0 등)
    public int D { get; set; }      // moDe (1~6: 1~3=모드, 4~6=속도)
    public int A { get; set; }      // 라인 번호 (1~127)
    public int L { get; set; }      // LED 번호 (0~70, 0=전체)
    public int R { get; set; }      // Red (0~255)
    public int G { get; set; }      // Green (0~255)
    public int B { get; set; }      // Blue (0~255)
    public int W { get; set; }      // 밝기 (0~22)
    public int U { get; set; }      // Update flag (M421 U1)
    public bool IsStart { get; set; }   // M421 S 커맨드 여부
    public bool IsEnd { get; set; }     // M0 커맨드 여부
    public bool IsUpdate { get; set; }  // M421 U 커맨드 여부

    public string ToGCode()
    {
        if (IsEnd) return "N0 M0";
        if (IsStart) return "N0 M421 S";
        if (IsUpdate) return $"N{N} M421 U{U}";
        return $"N{N} M421 D{D} A{A} L{L} R{R} G{G} B{B} w{W}";
    }

    public bool HasSameColor(LedCommand other)
    {
        return R == other.R && G == other.G && B == other.B && W == other.W;
    }

    public (int dr, int dg, int db, int dw) GetColorDelta(LedCommand previous)
    {
        return (R - previous.R, G - previous.G, B - previous.B, W - previous.W);
    }

    public override string ToString()
    {
        if (IsStart) return "[START]";
        return $"D{D} A{A} L{L} R{R} G{G} B{B} w{W}";
    }
}
