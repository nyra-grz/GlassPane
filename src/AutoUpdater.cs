using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace GlassPane;

internal sealed class UpdateInfo
{
    public required Version Version { get; init; }
    public required string TagName { get; init; }
    public required string ReleaseNotes { get; init; }
    public required string DownloadUrl { get; init; }
    public required long AssetSizeBytes { get; init; }
    public required string ReleasePageUrl { get; init; }

    public string VersionString => $"{Version.Major}.{Version.Minor}.{Math.Max(0, Version.Build)}";
}

internal sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public UpdateInfo? AvailableUpdate { get; init; }
    public string? ErrorMessage { get; init; }
}

internal static class AutoUpdater
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/nyra-grz/GlassPane/releases/latest";
    private const string ExpectedAssetName = "GlassPane.exe";

    private static readonly HttpClient Http = CreateHttpClient();

    public static Version CurrentVersion
    {
        get
        {
            var raw = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
            return new Version(raw.Major, raw.Minor, Math.Max(0, raw.Build));
        }
    }

    public static string CurrentVersionString =>
        $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}";

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GlassPane", CurrentVersionString));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static async Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await Http.GetAsync(LatestReleaseApiUrl, ct);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    ErrorMessage = $"GitHub antwortete mit Status {(int)response.StatusCode}."
                };
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            if (root.TryGetProperty("draft", out var draftProp) && draftProp.GetBoolean())
                return new UpdateCheckResult { Success = true };

            var tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            if (!TryParseTagVersion(tagName, out var remoteVersion))
                return new UpdateCheckResult { Success = true };

            if (remoteVersion <= CurrentVersion)
                return new UpdateCheckResult { Success = true };

            string? downloadUrl = null;
            long assetSize = 0;

            if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                    if (string.Equals(name, ExpectedAssetName, StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.TryGetProperty("browser_download_url", out var urlProp)
                            ? urlProp.GetString()
                            : null;
                        if (asset.TryGetProperty("size", out var sizeProp) && sizeProp.TryGetInt64(out var sz))
                            assetSize = sz;
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(downloadUrl))
                return new UpdateCheckResult { Success = true };

            var notes = root.TryGetProperty("body", out var bodyProp) ? (bodyProp.GetString() ?? "") : "";
            var htmlUrl = root.TryGetProperty("html_url", out var htmlProp)
                ? (htmlProp.GetString() ?? "https://github.com/nyra-grz/GlassPane/releases")
                : "https://github.com/nyra-grz/GlassPane/releases";

            return new UpdateCheckResult
            {
                Success = true,
                AvailableUpdate = new UpdateInfo
                {
                    Version = remoteVersion,
                    TagName = tagName ?? $"v{remoteVersion}",
                    ReleaseNotes = string.IsNullOrWhiteSpace(notes)
                        ? "Verbesserungen und Fehlerbehebungen."
                        : notes.Trim(),
                    DownloadUrl = downloadUrl,
                    AssetSizeBytes = assetSize,
                    ReleasePageUrl = htmlUrl
                }
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new UpdateCheckResult
            {
                Success = false,
                ErrorMessage = "Update-Prüfung fehlgeschlagen. Bitte überprüfe deine Internetverbindung."
            };
        }
    }

    public static async Task<string> DownloadUpdateAsync(
        UpdateInfo update,
        IProgress<(long Downloaded, long Total)> progress,
        CancellationToken ct)
    {
        var updatesDir = Path.Combine(AppSettings.DataDirectory, "Updates");
        Directory.CreateDirectory(updatesDir);

        var destPath = Path.Combine(updatesDir, $"GlassPane_{update.VersionString}.exe");
        var tempPath = destPath + ".part";

        using var downloadClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        downloadClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GlassPane", CurrentVersionString));

        using var response = await downloadClient.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        long totalBytes = response.Content.Headers.ContentLength ?? update.AssetSizeBytes;
        long totalRead = 0;

        await using (var source = await response.Content.ReadAsStreamAsync(ct))
        await using (var target = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
        {
            var buffer = new byte[81920];
            int bytesRead;
            while ((bytesRead = await source.ReadAsync(buffer, ct)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                totalRead += bytesRead;
                progress.Report((totalRead, totalBytes));
            }
        }

        // Verify valid Windows PE executable header ("MZ") and plausible minimum size
        var info = new FileInfo(tempPath);
        if (info.Length < 512 * 1024)
            throw new InvalidDataException("Die heruntergeladene Update-Datei ist unvollständig.");

        var header = new byte[2];
        await using (var check = File.OpenRead(tempPath))
        {
            int n = await check.ReadAsync(header, ct);
            if (n < 2 || header[0] != (byte)'M' || header[1] != (byte)'Z')
                throw new InvalidDataException("Die heruntergeladene Datei ist keine gültige Windows-Anwendung.");
        }

        File.Move(tempPath, destPath, overwrite: true);
        return destPath;
    }

    public static void LaunchInstallerAndReplace(string downloadedExePath)
    {
        var currentExePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExePath))
            throw new InvalidOperationException("Der aktuelle Programmpfad konnte nicht ermittelt werden.");

        int currentPid = Environment.ProcessId;
        var scriptPath = Path.Combine(Path.GetTempPath(), $"GlassPane_Update_{Guid.NewGuid():N}.ps1");

        string Esc(string s) => s.Replace("'", "''");

        var script = $$"""
            $ErrorActionPreference = 'SilentlyContinue'
            $oldPid = {{currentPid}}
            $src = '{{Esc(downloadedExePath)}}'
            $dst = '{{Esc(currentExePath)}}'

            try {
                Wait-Process -Id $oldPid -Timeout 15
            } catch {}
            Start-Sleep -Milliseconds 400

            $swapped = $false
            for ($i = 0; $i -lt 20; $i++) {
                try {
                    Move-Item -LiteralPath $src -Destination $dst -Force -ErrorAction Stop
                    $swapped = $true
                    break
                } catch {
                    Start-Sleep -Milliseconds 450
                }
            }

            if ($swapped) {
                Start-Process -FilePath $dst
            } elseif (Test-Path -LiteralPath $src) {
                Start-Process -FilePath $src
            }

            Remove-Item -LiteralPath $PSCommandPath -Force
            """;

        // UTF-8 with BOM so Windows PowerShell 5.1 reads Umlauts/Unicode paths reliably
        File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        bool needsElevation = !CanWriteToDirectory(Path.GetDirectoryName(currentExePath));

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = needsElevation
        };

        if (needsElevation)
            psi.Verb = "runas";

        Process.Start(psi);
    }

    private static bool CanWriteToDirectory(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return false;
        try
        {
            var probe = Path.Combine(dir, $".gp_write_test_{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryParseTagVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
            return false;

        var cleaned = tag.Trim().TrimStart('v', 'V');
        int dashIdx = cleaned.IndexOf('-');
        if (dashIdx > 0)
            cleaned = cleaned[..dashIdx];

        if (!Version.TryParse(cleaned, out var parsed) || parsed is null)
            return false;

        version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
        return true;
    }
}
