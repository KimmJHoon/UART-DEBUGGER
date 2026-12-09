using System;
using System.Collections.Generic;
using System.Linq;
using ClosedXML.Excel;
using JH_PACKAGE.Models;

namespace JH_PACKAGE.Services;

/// <summary>정리 결과를 xlsx로 저장. 표 하나가 워크시트 하나.</summary>
public static class DataSheetExcelWriter
{
    private const double MaxColumnWidth = 70;

    public static void Save(DataSheetResult result, string path)
    {
        using var wb = new XLWorkbook();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var table in result.Sheets)
        {
            var ws = wb.Worksheets.Add(UniqueSheetName(table.Name, used));

            for (int c = 0; c < table.Columns.Count; c++)
                ws.Cell(1, c + 1).Value = table.Columns[c];

            for (int r = 0; r < table.Rows.Count; r++)
            {
                var row = table.Rows[r];
                for (int c = 0; c < row.Count; c++)
                    ws.Cell(r + 2, c + 1).SetValue(row[c]);
            }

            int colCount = Math.Max(table.Columns.Count, table.Rows.Count == 0 ? 0 : table.Rows.Max(x => x.Count));
            if (colCount == 0) continue;

            var header = ws.Range(1, 1, 1, colCount);
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#f5f5f7");

            var all = ws.Range(1, 1, table.Rows.Count + 1, colCount);
            all.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            all.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            all.Style.Border.InsideBorderColor = XLColor.FromHtml("#e0e0e0");
            all.Style.Border.OutsideBorderColor = XLColor.FromHtml("#e0e0e0");
            all.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            all.Style.Alignment.WrapText = true;

            ws.Columns(1, colCount).AdjustToContents();
            foreach (var col in ws.Columns(1, colCount))
                if (col.Width > MaxColumnWidth) col.Width = MaxColumnWidth;

            ws.SheetView.FreezeRows(1);
        }

        wb.SaveAs(path);
    }

    private static string UniqueSheetName(string name, HashSet<string> used)
    {
        var clean = new string((name ?? "").Where(ch => !"\\/?*[]:".Contains(ch)).ToArray()).Trim().Trim('\'');
        if (clean.Length == 0) clean = "Sheet";
        if (clean.Length > 31) clean = clean[..31];

        string candidate = clean;
        for (int n = 2; !used.Add(candidate); n++)
        {
            string suffix = $" ({n})";
            candidate = (clean.Length + suffix.Length > 31 ? clean[..(31 - suffix.Length)] : clean) + suffix;
        }
        return candidate;
    }
}
