using System.Text.Json;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Services;

public sealed class AiChatMessageRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public bool IsUser { get; set; }
    public string Text { get; set; } = string.Empty;
    public string TimestampText { get; set; } = string.Empty;
    public string MetaText { get; set; } = string.Empty;
    public AnalystStructuredCardDto? Card { get; set; }
}

public sealed class AiChatSessionRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Percakapan Baru";
    public string OriginPageTitle { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public int PeriodDays { get; set; } = 30;
    public string Warehouse { get; set; } = string.Empty;
    public int LeadTimeDays { get; set; } = 5;
    public bool IncludeWebSearch { get; set; }
    public List<AiChatMessageRecord> Messages { get; set; } = [];
}

/// <summary>
/// Menyimpan riwayat multi-sesi percakapan Asisten AI secara lokal (maks 30 sesi terbaru).
/// </summary>
public sealed class AiChatHistoryStore
{
    private const int MaxSessions = 30;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath;
    private readonly object _sync = new();

    public AiChatHistoryStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SIMPOSBackOffice");
        _filePath = Path.Combine(dir, "ai_chat_sessions.json");
    }

    public AiChatHistoryStore(string customFilePath)
    {
        _filePath = customFilePath;
    }

    public List<AiChatSessionRecord> LoadSessions()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_filePath)) return [];
                var json = File.ReadAllText(_filePath);
                var items = JsonSerializer.Deserialize<List<AiChatSessionRecord>>(json, JsonOpts) ?? [];
                return items
                    .OrderByDescending(s => s.UpdatedAt)
                    .Take(MaxSessions)
                    .ToList();
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "AiChatHistoryStore.LoadSessions failed");
                return [];
            }
        }
    }

    public void SaveSessions(IEnumerable<AiChatSessionRecord> sessions)
    {
        lock (_sync)
        {
            try
            {
                var dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var trimmed = sessions
                    .OrderByDescending(s => s.UpdatedAt)
                    .Take(MaxSessions)
                    .ToList();

                var tmp = _filePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(trimmed, JsonOpts));
                File.Move(tmp, _filePath, overwrite: true);
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "AiChatHistoryStore.SaveSessions failed");
            }
        }
    }
}

