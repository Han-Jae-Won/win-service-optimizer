using System.Diagnostics;
using System.ServiceProcess;
using System.Text.Json;
using Microsoft.Win32;

namespace WinServiceOptimizer;

/// <summary>바꾸기 전 서비스 상태 (되돌리기용)</summary>
public sealed class SavedState
{
    public string Name { get; set; } = "";
    /// <summary>2 자동, 3 수동, 4 사용 안 함</summary>
    public int Start { get; set; }
    public bool Delayed { get; set; }
    public bool WasRunning { get; set; }
}

public static class ServiceManager
{
    public static readonly string DataDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinServiceOptimizer");
    private static readonly string BackupPath = Path.Combine(DataDir, "backup.json");
    private static readonly string LogPath = Path.Combine(DataDir, "log.txt");

    public static bool HasBackup => File.Exists(BackupPath);

    public static void Log(string message)
    {
        Directory.CreateDirectory(DataDir);
        File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
    }

    /// <summary>이 PC에 서비스가 없으면 null</summary>
    public static SavedState? ReadState(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{name}");
        if (key?.GetValue("Start") is not int start) return null;
        bool delayed = key.GetValue("DelayedAutostart") is int d && d == 1;
        bool running = false;
        try
        {
            using var sc = new ServiceController(name);
            running = sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending;
        }
        catch (InvalidOperationException) { return null; }
        return new SavedState { Name = name, Start = start, Delayed = delayed, WasRunning = running };
    }

    public static string Describe(SavedState? s)
    {
        if (s is null) return "이 PC에 없음";
        string start = s.Start switch
        {
            2 => s.Delayed ? "자동(지연)" : "자동",
            3 => "수동",
            4 => "사용 안 함",
            _ => "기타",
        };
        return (s.WasRunning ? "실행 중" : "중지됨") + " · " + start;
    }

    /// <summary>고른 서비스를 끄고 "사용 안 함"으로 바꿉니다. 결과 메시지 목록을 돌려줍니다.</summary>
    public static List<string> Disable(IEnumerable<ServiceInfo> services)
    {
        var results = new List<string>();
        var backup = LoadBackup();

        foreach (var svc in services)
        {
            if (svc.Tier == "never")
            {
                results.Add($"{svc.Display}: 끄면 안 되는 서비스라 건너뜀");
                continue;
            }

            var state = ReadState(svc.Name);
            if (state is null)
            {
                results.Add($"{svc.Display}: 이 PC에 없음");
                continue;
            }

            // 처음 바꿀 때의 상태만 저장해서, 여러 번 실행해도 원래 상태를 잃지 않게 합니다.
            if (!backup.ContainsKey(svc.Name)) backup[svc.Name] = state;
            SaveBackup(backup);

            try
            {
                RunSc($"config \"{svc.Name}\" start= disabled");
                StopService(svc.Name);
                results.Add($"{svc.Display}: 끔");
                Log($"끔: {svc.Name}");
            }
            catch (Exception ex)
            {
                results.Add($"{svc.Display}: 실패 ({ex.Message})");
                Log($"실패: {svc.Name} - {ex.Message}");
            }
        }
        return results;
    }

    /// <summary>백업해 둔 원래 상태로 모두 되돌립니다.</summary>
    public static List<string> Restore()
    {
        var results = new List<string>();
        var backup = LoadBackup();
        var failed = new Dictionary<string, SavedState>();

        foreach (var s in backup.Values)
        {
            try
            {
                string start = s.Start switch
                {
                    2 => s.Delayed ? "delayed-auto" : "auto",
                    3 => "demand",
                    4 => "disabled",
                    _ => "demand",
                };
                RunSc($"config \"{s.Name}\" start= {start}");
                if (s.WasRunning) StartService(s.Name);
                results.Add($"{s.Name}: 되돌림");
                Log($"되돌림: {s.Name} (start={start}, 실행={s.WasRunning})");
            }
            catch (Exception ex)
            {
                failed[s.Name] = s;
                results.Add($"{s.Name}: 되돌리기 실패 ({ex.Message})");
                Log($"되돌리기 실패: {s.Name} - {ex.Message}");
            }
        }

        // 실패한 항목은 백업에 남겨서 다시 시도할 수 있게 합니다.
        if (failed.Count == 0) File.Delete(BackupPath);
        else SaveBackup(failed);
        return results;
    }

    private static void StopService(string name)
    {
        using var sc = new ServiceController(name);
        if (sc.Status is ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending) return;
        if (!sc.CanStop) return; // 다음 재부팅부터 꺼집니다.
        sc.Stop(); // 이 서비스에 의존하는 서비스도 함께 멈춥니다.
        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
    }

    private static void StartService(string name)
    {
        using var sc = new ServiceController(name);
        if (sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending) return;
        sc.Start();
        sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
    }

    private static void RunSc(string args)
    {
        var psi = new ProcessStartInfo("sc.exe", args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("sc.exe 실행 실패");
        string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new InvalidOperationException($"sc.exe 오류 {p.ExitCode}: {output.Trim()}");
    }

    private static Dictionary<string, SavedState> LoadBackup()
    {
        if (!File.Exists(BackupPath)) return new();
        var list = JsonSerializer.Deserialize<List<SavedState>>(File.ReadAllText(BackupPath)) ?? new();
        return list.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
    }

    private static void SaveBackup(Dictionary<string, SavedState> backup)
    {
        Directory.CreateDirectory(DataDir);
        var json = JsonSerializer.Serialize(backup.Values.ToList(), new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(BackupPath, json);
    }
}
