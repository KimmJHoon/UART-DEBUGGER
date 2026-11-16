using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using JH_PACKAGE.Models;

namespace JH_PACKAGE.Services;

/// <summary>
/// 저장된 SSH 접속 목록. %APPDATA%\JH_PACKAGE\ssh_hosts.json 에 보관하며
/// 앱 전체(콘솔 패널 4개 + 관리창)가 같은 컬렉션을 공유한다.
/// 기록은 추가/삭제/편집 같은 실제 사용자 동작에만 묶는다.
/// </summary>
public static class SshHostStore
{
    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JH_PACKAGE");
    private static readonly string FilePath = Path.Combine(Dir, "ssh_hosts.json");

    public static ObservableCollection<SshHost> Hosts { get; } = new();

    static SshHostStore() => Load();

    private static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var list = JsonSerializer.Deserialize<List<SshHost>>(File.ReadAllText(FilePath));
            if (list == null) return;
            foreach (var h in list) { Track(h); Hosts.Add(h); }
        }
        catch { }
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Hosts, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping   // 한글 별칭이 그대로 보이게
            }));
        }
        catch { }
    }

    public static SshHost Add()
    {
        var h = new SshHost();
        Track(h);
        Hosts.Add(h);
        Save();
        return h;
    }

    public static void Remove(SshHost h)
    {
        if (!Hosts.Remove(h)) return;
        h.PropertyChanged -= OnHostEdited;
        Save();
    }

    private static void Track(SshHost h) => h.PropertyChanged += OnHostEdited;

    private static void OnHostEdited(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SshHost.Label) or nameof(SshHost.Host) or nameof(SshHost.Port))
            Save();
    }
}
