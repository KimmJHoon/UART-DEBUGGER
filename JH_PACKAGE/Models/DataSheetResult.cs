using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace JH_PACKAGE.Models;

/// <summary>데이터시트 정리 결과. 시트 하나가 Excel 워크시트 하나가 된다.</summary>
public class DataSheetResult
{
    [JsonPropertyName("part_name")] public string PartName { get; set; } = "";
    [JsonPropertyName("summary")] public string Summary { get; set; } = "";
    [JsonPropertyName("sheets")] public List<DataSheetTable> Sheets { get; set; } = new();
}

public class DataSheetTable
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("columns")] public List<string> Columns { get; set; } = new();
    [JsonPropertyName("rows")] public List<List<string>> Rows { get; set; } = new();
}
