using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using JH_PACKAGE.Models;

namespace JH_PACKAGE.Services;

/// <summary>
/// 데이터시트 PDF를 이 PC에 설치된 Claude Code CLI(`claude -p`)로 보내 표 묶음(JSON)으로 정리해 받는다.
/// CLI에 로그인된 구독 계정의 사용량으로 처리된다.
/// </summary>
public class DataSheetSummarizer
{
    /// <summary>요청 한도 32MB에서 base64 증가분(4/3)을 뺀 원본 PDF 상한.</summary>
    public const long MaxPdfBytes = 23L * 1024 * 1024;

    private const string SystemPrompt =
        "너는 전자 부품 데이터시트를 펌웨어·하드웨어 엔지니어가 바로 쓸 수 있게 표로 정리한다. 도구는 쓰지 않고 첨부된 PDF만 보고 답한다.";

    private const string Instructions = """
        첨부한 데이터시트를 정리해 줘.

        출력은 Excel 워크북이 된다. sheets의 각 항목이 워크시트 하나다.
        - 첫 시트는 "개요": 부품의 핵심 스펙을 항목/값/쪽 열로 정리한다.
        - 나머지 시트는 부품 종류에 맞게 고른다. 예: 절대 최대 정격, 전기적 특성, 핀맵,
          레지스터(비트필드 포함), 인터페이스 타이밍, 동작 모드, 보호 기능, 계산식, 설계 주의사항.
          모터 드라이버면 전류 설정식·초퍼 설정·보호 기능을, 통신 칩이면 프레임 구조·명령·상태값을 넣는다.
        - 데이터시트에 없는 종류의 시트는 만들지 않는다.
        - 원문에서 서로 모순되거나 오기로 보이는 곳이 있으면 마지막에 "원문 오류" 시트로 모은다.

        규칙:
        - 모든 시트의 마지막 열은 "쪽"이고, 그 행의 근거가 된 PDF 쪽 번호를 적는다.
        - 수치, 단위, 기호(±, µ, Ω, ℃ 등), 레지스터 주소, 비트 위치는 원문 그대로 옮긴다. 추측해서 채우지 않는다.
        - 원문에 값이 없는 칸은 빈 문자열로 둔다.
        - 핀 이름, 레지스터 이름, 기호는 원문 표기를 유지하고, 설명은 한국어로 쓴다.
        - 모든 행의 칸 수는 그 시트의 columns 개수와 같아야 한다.
        - 시트 이름은 31자 이하로 하고 \ / ? * [ ] : 문자를 쓰지 않는다.
        - summary에는 이 부품이 무엇인지 한두 문장으로 쓴다. part_name은 부품 번호만 쓴다.
        """;

    private static readonly string SchemaJson = JsonSerializer.Serialize(new
    {
        type = "object",
        properties = new
        {
            part_name = new { type = "string" },
            summary = new { type = "string" },
            sheets = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    properties = new
                    {
                        name = new { type = "string" },
                        columns = new { type = "array", items = new { type = "string" } },
                        rows = new
                        {
                            type = "array",
                            items = new { type = "array", items = new { type = "string" } }
                        }
                    },
                    required = new[] { "name", "columns", "rows" },
                    additionalProperties = false
                }
            }
        },
        required = new[] { "part_name", "summary", "sheets" },
        additionalProperties = false
    });

    /// <param name="progress">지금까지 받은 글자 수.</param>
    public async Task<DataSheetResult> SummarizeAsync(
        string pdfPath, IProgress<int>? progress, CancellationToken ct)
    {
        var info = new FileInfo(pdfPath);
        if (info.Length > MaxPdfBytes)
            throw new InvalidOperationException(
                $"PDF가 너무 큽니다 ({info.Length / 1024.0 / 1024.0:F1}MB). 한 번에 보낼 수 있는 크기는 약 {MaxPdfBytes / 1024 / 1024}MB입니다.");

        string base64 = Convert.ToBase64String(await File.ReadAllBytesAsync(pdfPath, ct));

        string input = JsonSerializer.Serialize(new
        {
            type = "user",
            message = new
            {
                role = "user",
                content = new object[]
                {
                    new
                    {
                        type = "document",
                        source = new { type = "base64", media_type = "application/pdf", data = base64 }
                    },
                    new { type = "text", text = Instructions }
                }
            }
        });

        var psi = CreateStartInfo();
        using var process = new Process { StartInfo = psi };
        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Claude Code를 실행하지 못했습니다: {ex.Message}");
        }

        await using var kill = ct.Register(() =>
        {
            try { process.Kill(entireProcessTree: true); } catch { }
        });

        var stderrTask = process.StandardError.ReadToEndAsync(ct);

        await process.StandardInput.WriteLineAsync(input.AsMemory(), ct);
        process.StandardInput.Close();

        JsonElement? resultEvent = null;
        int chars = 0;

        while (await process.StandardOutput.ReadLineAsync(ct) is { } line)
        {
            if (line.Length == 0) continue;
            JsonDocument doc;
            try { doc = JsonDocument.Parse(line); }
            catch (JsonException) { continue; }

            using (doc)
            {
                var root = doc.RootElement;
                if (!root.TryGetProperty("type", out var type)) continue;

                if (type.GetString() == "stream_event")
                {
                    chars += DeltaLength(root);
                    progress?.Report(chars);
                }
                else if (type.GetString() == "result")
                {
                    resultEvent = root.Clone();
                    break;
                }
                else if (type.GetString() == "assistant" && ApiError(root) is { } apiError)
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    throw ToException(apiError);
                }
            }
        }

        ct.ThrowIfCancellationRequested();

        if (resultEvent is not { } result)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            string err = "";
            try { err = (await stderrTask).Trim(); } catch { }
            throw new InvalidOperationException(
                "Claude Code가 결과 없이 끝났습니다." + (err.Length > 0 ? " " + Shorten(err) : ""));
        }

        try { process.Kill(entireProcessTree: true); } catch { }

        string text = result.TryGetProperty("result", out var r) && r.ValueKind == JsonValueKind.String
            ? r.GetString() ?? ""
            : "";

        if (result.TryGetProperty("is_error", out var isError) && isError.ValueKind == JsonValueKind.True)
        {
            throw ToException(text);
        }

        DataSheetResult? parsed;
        try
        {
            parsed = result.TryGetProperty("structured_output", out var so) && so.ValueKind == JsonValueKind.Object
                ? so.Deserialize<DataSheetResult>()
                : JsonSerializer.Deserialize<DataSheetResult>(StripFence(text));
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"정리 결과를 읽지 못했습니다: {ex.Message}");
        }

        if (parsed == null || parsed.Sheets.Count == 0)
            throw new InvalidOperationException("정리 결과가 비어 있습니다.");
        return parsed;
    }

    private static ProcessStartInfo CreateStartInfo()
    {
        var psi = new ProcessStartInfo
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetTempPath(),
        };

        string? exe = FindOnPath("claude.exe");
        string? cli = null;
        if (exe == null && FindOnPath("claude.cmd") is { } cmd)
        {
            string package = Path.Combine(Path.GetDirectoryName(cmd)!, "node_modules", "@anthropic-ai", "claude-code");
            string packageExe = Path.Combine(package, "bin", "claude.exe");
            string packageCli = Path.Combine(package, "cli.js");
            if (File.Exists(packageExe)) exe = packageExe;
            else if (File.Exists(packageCli)) cli = packageCli;
        }

        if (exe != null)
        {
            psi.FileName = exe;
        }
        else if (cli != null)
        {
            psi.FileName = "node";
            psi.ArgumentList.Add(cli);
        }
        else
        {
            throw new InvalidOperationException(
                "Claude Code CLI를 찾지 못했습니다. 설치 후 claude 를 실행해 로그인하세요.");
        }

        foreach (var arg in new[]
                 {
                     "-p",
                     "--input-format", "stream-json",
                     "--output-format", "stream-json",
                     "--verbose",
                     "--include-partial-messages",
                     "--tools", "",
                     "--no-session-persistence",
                     "--strict-mcp-config",
                     "--system-prompt", SystemPrompt,
                     "--json-schema", SchemaJson,
                 })
            psi.ArgumentList.Add(arg);

        psi.Environment.Remove("ANTHROPIC_API_KEY");
        psi.Environment.Remove("ANTHROPIC_AUTH_TOKEN");
        return psi;
    }

    private static string? FindOnPath(string fileName)
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;
            try
            {
                string candidate = Path.Combine(dir.Trim(), fileName);
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException) { }
        }
        return null;
    }

    private static string? ApiError(JsonElement assistantEvent)
    {
        if (!assistantEvent.TryGetProperty("message", out var message) ||
            !message.TryGetProperty("content", out var content) ||
            content.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var block in content.EnumerateArray())
            if (block.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String &&
                t.GetString() is { } text && text.StartsWith("API Error", StringComparison.Ordinal))
                return text;
        return null;
    }

    private static InvalidOperationException ToException(string text) =>
        text.Contains("401") || text.Contains("/login", StringComparison.OrdinalIgnoreCase)
            ? new InvalidOperationException(
                "Claude Code 로그인이 필요합니다. 터미널에서 claude 를 실행해 /login 하세요.")
            : new InvalidOperationException("Claude Code 오류: " + Shorten(text));

    private static int DeltaLength(JsonElement streamEvent)
    {
        if (!streamEvent.TryGetProperty("event", out var ev) ||
            !ev.TryGetProperty("delta", out var delta) ||
            delta.ValueKind != JsonValueKind.Object)
            return 0;

        foreach (var key in new[] { "text", "partial_json", "thinking" })
            if (delta.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
                return v.GetString()?.Length ?? 0;
        return 0;
    }

    private static string StripFence(string text)
    {
        text = text.Trim();
        int start = text.IndexOf('{');
        int end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : text;
    }

    private static string Shorten(string s) => s.Length > 300 ? s[..300] + "…" : s;
}
