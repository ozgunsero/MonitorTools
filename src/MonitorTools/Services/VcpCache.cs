using System.IO;
using System.Text.Json;

namespace MonitorTools.Services;

/// <summary>
/// Tam VCP taramasında bulunan kodları model bazında saklar (%LocalAppData%\MonitorTools\vcp-cache).
/// Aynı model yeniden açıldığında 00–FF taraması (~25 sn) yerine yalnızca bu kodlar okunur.
/// </summary>
public sealed class VcpCache(string? directory = null)
{
    private readonly string _directory = directory ?? Path.Combine(SettingsService.LocalDirectory, "vcp-cache");

    public IReadOnlyList<byte>? Load(string modelKey)
    {
        try
        {
            var path = PathFor(modelKey);
            if (!File.Exists(path))
                return null;

            var entry = JsonSerializer.Deserialize<CacheEntry>(File.ReadAllText(path));
            return entry?.Codes.Select(c => (byte)c).ToArray();
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void Save(string modelKey, IEnumerable<byte> codes)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var entry = new CacheEntry(modelKey, DateTimeOffset.Now, codes.Select(c => (int)c).Order().ToArray());
            File.WriteAllText(PathFor(modelKey), JsonSerializer.Serialize(entry));
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void Clear(string modelKey)
    {
        try
        {
            File.Delete(PathFor(modelKey));
        }
        catch (IOException)
        {
        }
    }

    internal string PathFor(string modelKey)
    {
        var safe = new string(modelKey.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_').ToArray());
        return Path.Combine(_directory, (safe.Length == 0 ? "monitor" : safe) + ".json");
    }

    private sealed record CacheEntry(string Model, DateTimeOffset Scanned, int[] Codes);
}
