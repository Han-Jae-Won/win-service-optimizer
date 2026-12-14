using System.Text.Json;

namespace WinServiceOptimizer;

/// <summary>data/services.json 의 한 항목</summary>
public sealed class ServiceInfo
{
    public string Name { get; set; } = "";
    public string Display { get; set; } = "";
    /// <summary>safe(안전) / caution(주의) / never(끄지 마세요)</summary>
    public string Tier { get; set; } = "";
    public bool DefaultOn { get; set; }
    public string? When { get; set; }
    public string Effect { get; set; } = "";
}

public static class ServiceCatalog
{
    private sealed class CatalogFile
    {
        public List<ServiceInfo> Services { get; set; } = new();
    }

    public static List<ServiceInfo> Load()
    {
        using var stream = typeof(ServiceCatalog).Assembly.GetManifestResourceStream("services.json")
            ?? throw new InvalidOperationException("서비스 목록(services.json)을 찾을 수 없습니다.");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var file = JsonSerializer.Deserialize<CatalogFile>(stream, options)
            ?? throw new InvalidOperationException("서비스 목록을 읽을 수 없습니다.");
        return file.Services;
    }
}
