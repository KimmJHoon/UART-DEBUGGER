using System;
using System.Collections.Generic;
using System.Text;
using ClosedXML.Excel;

namespace JH_PACKAGE.Services;

/// <summary>
/// 엑셀(셀 배경색 + 값) → LED NC 변환기.
/// STATUS LED SW.py 포팅: 셀 채우기색 = RGB, 셀 값 = 밝기(w, 0~4 클램프),
/// 각 행의 A열 값이 모드(D1~D6)를 결정. 격자 행 2~125 × 열 71→2.
/// 출력은 C 문자열 리터럴 포맷.
/// </summary>
public class ExcelLedConverter
{
    /// <summary>워크북의 시트명 목록을 순서대로 반환.</summary>
    public List<string> GetSheetNames(string excelPath)
    {
        var names = new List<string>();
        using var wb = new XLWorkbook(excelPath);
        foreach (var ws in wb.Worksheets)
            names.Add(ws.Name);
        return names;
    }

    /// <summary>선택 시트를 LED NC 문자열로 변환.</summary>
    public string Convert(string excelPath, string sheetName)
    {
        using var wb = new XLWorkbook(excelPath);
        var ws = wb.Worksheet(sheetName);

        var sb = new StringBuilder();
        sb.Append("\"N0 M421 S\\n\" \\\n"); // 헤더

        int lastR = 0, lastG = 0, lastB = 0; // 파이썬 원본의 색상 유지 동작 재현

        for (int j = 2; j <= 125; j++)          // 행 2..125  -> A = j-1
        {
            if (!TryGetInt(ws.Cell(j, 1).Value, out int scenarioMode))
                continue; // A열이 정수가 아니면 행 스킵 (원본은 예외였음)

            for (int i = 71; i >= 2; i--)        // 열 71..2   -> L = 72-i
            {
                var cell = ws.Cell(j, i);

                if (TryGetCellRgb(cell, out int r, out int g, out int b))
                {
                    lastR = r; lastG = g; lastB = b;
                }
                int red = lastR, green = lastG, blue = lastB;

                int cellVal = 0;
                TryGetInt(cell.Value, out cellVal);
                if (cellVal > 4) cellVal = 4;
                else if (cellVal < 0) cellVal = 0;

                string? outStr = scenarioMode switch
                {
                    1 => $"N0 M421 D1 A{j - 1} L{72 - i} R{red} G{green} B{blue} w{cellVal}",
                    2 => $"N0 M421 D2 A{j - 1} L{72 - i} R{red} G{green} B{blue} w{cellVal}",
                    3 => $"N0 M421 D3 A{j - 1} L{72 - i} R{red} G{green} B{blue} w{cellVal}",
                    4 => $"N0 M421 D4 A{j - 1} L{72 - i} R{red} G{green} B{blue} w{cellVal}",
                    5 => $"N0 M421 D5 A{j - 1} L{72 - i} R{red} G{green} B{blue} w{cellVal}",
                    6 => $"N0 M421 D6 A{j - 1} L{72 - i} R{red} G{green} B{blue} w{cellVal}",
                    _ => null
                };

                if (outStr != null)
                    sb.Append($"\"{outStr}\\n\" \\\n");
            }
        }

        sb.Append("\"N0 M0\\n\";"); // 종료
        return sb.ToString();
    }

    /// <summary>기본 출력 파일명: {시트}.nc</summary>
    public string DefaultFileName(string sheetName)
        => $"{sheetName}.nc";

    private static bool TryGetInt(XLCellValue value, out int result)
    {
        result = 0;
        if (value.IsNumber)
        {
            result = (int)value.GetNumber();
            return true;
        }
        if (value.IsText && int.TryParse(value.GetText(), out int t))
        {
            result = t;
            return true;
        }
        return false;
    }

    private static bool TryGetCellRgb(IXLCell cell, out int r, out int g, out int b)
    {
        r = g = b = 0;
        var fill = cell.Style.Fill;
        if (fill.PatternType == XLFillPatternValues.None)
            return false;

        var color = fill.BackgroundColor;
        if (color == null || color.ColorType != XLColorType.Color)
            return false;

        var c = color.Color;
        r = c.R; g = c.G; b = c.B;
        return true;
    }
}
