using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MonitorTools.Models;

namespace MonitorTools.Services;

/// <summary>
/// Ayarları %AppData%\MonitorTools\settings.json dosyasında tutar. Yazma atomiktir
/// (geçici dosya + değiştir) ve art arda gelen kayıtlar birleştirilir.
/// </summary>
public sealed class SettingsService
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly object _sync = new();
    private CancellationTokenSource? _pendingSave;

    public SettingsService(string? directory = null)
    {
        Directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorTools");
        FilePath = Path.Combine(Directory, "settings.json");
        Current = Load();
    }

    public string Directory { get; }

    public string FilePath { get; }

    public AppSettings Current { get; private set; }

    /// <summary>Yerel önbellek klasörü (%LocalAppData%\MonitorTools).</summary>
    public static string LocalDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorTools");

    private AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions);
                if (settings is not null)
                    return settings;
            }
        }
        catch (Exception)
        {
            // Bozuk dosya: yedeğini al, varsayılanlarla devam et.
            TryBackupCorruptFile();
        }

        return new AppSettings();
    }

    private void TryBackupCorruptFile()
    {
        try
        {
            File.Copy(FilePath, FilePath + ".bad", overwrite: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Ayarları hemen diske yazar.</summary>
    public void Save()
    {
        lock (_sync)
        {
            _pendingSave?.Cancel();
            _pendingSave = null;

            System.IO.Directory.CreateDirectory(Directory);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Current, JsonOptions));
            File.Move(temp, FilePath, overwrite: true);
        }
    }

    /// <summary>Kısa bir gecikmeyle kaydeder; arada gelen istekler tek yazmaya iner.</summary>
    public async void SaveSoon()
    {
        CancellationTokenSource cts;
        lock (_sync)
        {
            _pendingSave?.Cancel();
            cts = _pendingSave = new CancellationTokenSource();
        }

        try
        {
            await Task.Delay(800, cts.Token);
            Save();
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
    }

    // ───────────────────────────── Belirteç (DPAPI) ─────────────────────────────

    public string? GetToken()
    {
        if (string.IsNullOrEmpty(Current.Update.EncryptedToken))
            return null;

        try
        {
            var data = ProtectedData.Unprotect(Convert.FromBase64String(Current.Update.EncryptedToken), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(data);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void SetToken(string? token)
    {
        Current.Update.EncryptedToken = string.IsNullOrWhiteSpace(token)
            ? null
            : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token.Trim()), null, DataProtectionScope.CurrentUser));
        SaveSoon();
    }
}
