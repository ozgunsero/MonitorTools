using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using MonitorTools.Localization;

namespace MonitorTools.Services;

/// <summary>GitHub'daki son sürüm.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string Name, string Notes, string HtmlUrl, ReleaseAsset? Asset)
{
    public bool IsNewerThan(Version current) => Version > current;
}

/// <summary>Sürüme ekli indirilebilir dosya. Sha256 GitHub'ın "digest" alanından gelir (varsa).</summary>
public sealed record ReleaseAsset(string Name, long Size, string ApiUrl, string? Sha256);

public sealed class UpdateException(string message) : Exception(message);

/// <summary>
/// GitHub Releases üzerinden güncelleme: son sürümü sorgular, .exe dosyasını indirir, boyut ve
/// SHA-256 özetini doğrular, çalışan dosyayı yenisiyle değiştirip uygulamayı yeniden başlatır.
/// Private depolar için erişim belirteci (yalnızca okuma: "Contents: Read") gerekir.
/// </summary>
public sealed class UpdateService(SettingsService settings)
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MonitorTools-Updater", AppInfo.VersionText));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }

    /// <summary>"v2.1.0", "2.1", "V3.0.0-beta" → Version.</summary>
    public static bool TryParseVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
            return false;

        var text = tag.Trim().TrimStart('v', 'V');
        var dash = text.IndexOfAny(['-', '+']);
        if (dash >= 0)
            text = text[..dash];

        if (!Version.TryParse(text.Contains('.') ? text : text + ".0", out var parsed))
            return false;

        version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
        return true;
    }

    /// <summary>Sürümün dosyaları arasından Windows x64 .exe'yi seçer.</summary>
    public static ReleaseAsset? PickAsset(IEnumerable<ReleaseAsset> assets)
    {
        var exes = assets.Where(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)).ToArray();
        return exes.FirstOrDefault(a => a.Name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
               ?? exes.FirstOrDefault(a => a.Name.StartsWith("MonitorTools", StringComparison.OrdinalIgnoreCase))
               ?? exes.FirstOrDefault();
    }

    private HttpRequestMessage NewRequest(string url, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        if (settings.GetToken() is { Length: > 0 } token)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    public async Task<UpdateInfo> GetLatestAsync(CancellationToken cancellationToken = default)
    {
        var u = settings.Current.Update;
        var url = $"https://api.github.com/repos/{Uri.EscapeDataString(u.Owner)}/{Uri.EscapeDataString(u.Repository)}/releases/latest";

        using var request = NewRequest(url, "application/vnd.github+json");
        using var response = await Http.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new UpdateException(settings.GetToken() is null ? Loc.T("UpdateNotFoundNoToken") : Loc.T("UpdateNotFound"));
        if (response.StatusCode is HttpStatusCode.Unauthorized)
            throw new UpdateException(Loc.T("UpdateUnauthorized"));
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            throw new UpdateException(Loc.T("UpdateRateLimited"));
        if (!response.IsSuccessStatusCode)
            throw new UpdateException(Loc.F("UpdateHttpError", (int)response.StatusCode));

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = json.RootElement;

        var tag = root.GetProperty("tag_name").GetString() ?? string.Empty;
        if (!TryParseVersion(tag, out var version))
            throw new UpdateException(Loc.F("UpdateBadTag", tag));

        var assets = new List<ReleaseAsset>();
        if (root.TryGetProperty("assets", out var list))
        {
            foreach (var a in list.EnumerateArray())
            {
                var digest = a.TryGetProperty("digest", out var d) ? d.GetString() : null;
                assets.Add(new ReleaseAsset(
                    a.GetProperty("name").GetString() ?? string.Empty,
                    a.GetProperty("size").GetInt64(),
                    a.GetProperty("url").GetString() ?? string.Empty,
                    digest is not null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..] : null));
            }
        }

        return new UpdateInfo(
            version,
            tag,
            root.TryGetProperty("name", out var name) ? name.GetString() ?? tag : tag,
            root.TryGetProperty("body", out var body) ? body.GetString() ?? string.Empty : string.Empty,
            root.TryGetProperty("html_url", out var html) ? html.GetString() ?? string.Empty : string.Empty,
            PickAsset(assets));
    }

    /// <summary>Dosyayı geçici klasöre indirir ve doğrular; yolunu döndürür.</summary>
    public async Task<string> DownloadAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken cancellationToken = default)
    {
        if (update.Asset is not { } asset)
            throw new UpdateException(Loc.T("UpdateNoAsset"));

        var directory = Path.Combine(Path.GetTempPath(), "MonitorTools-update");
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, $"MonitorTools-{update.Version}.exe");

        // API adresi + application/octet-stream: private depolarda da çalışır; .NET, başka sunucuya
        // yönlendirmede Authorization başlığını göndermez.
        using var request = NewRequest(asset.ApiUrl, "application/octet-stream");
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new UpdateException(Loc.F("UpdateHttpError", (int)response.StatusCode));

        var total = response.Content.Headers.ContentLength ?? asset.Size;
        await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
        await using (var output = File.Create(target))
        {
            var buffer = new byte[81920];
            long read = 0;
            int n;
            while ((n = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, n), cancellationToken);
                read += n;
                if (total > 0)
                    progress?.Report((double)read / total);
            }
        }

        var info = new FileInfo(target);
        if (asset.Size > 0 && info.Length != asset.Size)
            throw new UpdateException(Loc.T("UpdateSizeMismatch"));

        if (asset.Sha256 is { Length: > 0 } expected)
        {
            await using var file = File.OpenRead(target);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(file, cancellationToken));
            if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new UpdateException(Loc.T("UpdateHashMismatch"));
        }

        return target;
    }

    /// <summary>
    /// Çalışan .exe'yi ".old" olarak yeniden adlandırır (Windows buna izin verir), yenisini yerine koyar
    /// ve yeni sürümü başlatır. Çağıran taraf ardından uygulamayı kapatmalıdır.
    /// </summary>
    public static void InstallAndRestart(string downloadedPath)
    {
        var current = AppInfo.ExecutablePath;
        var old = current + ".old";

        try
        {
            if (File.Exists(old))
                File.Delete(old);
            File.Move(current, old);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UpdateException(Loc.F("UpdateNoWriteAccess", Path.GetDirectoryName(current)));
        }

        try
        {
            File.Move(downloadedPath, current);
        }
        catch (Exception)
        {
            File.Move(old, current); // geri al
            throw;
        }

        Process.Start(new ProcessStartInfo(current, "--updated") { UseShellExecute = false });
    }

    /// <summary>Önceki güncellemeden kalan ".old" dosyasını siler.</summary>
    public static void CleanupPreviousVersion()
    {
        try
        {
            var old = AppInfo.ExecutablePath + ".old";
            if (File.Exists(old))
                File.Delete(old);
        }
        catch (Exception)
        {
            // Eski sürüm hâlâ kapanıyor olabilir; bir sonraki açılışta silinir.
        }
    }
}
