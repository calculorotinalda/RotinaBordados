using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace RotinaBordados.App.Services;

public sealed class UpdateManifest
{
    public string ProductName { get; set; } = "RotinaBordados Studio Pro";
    public string Version { get; set; } = "1.0.0";
    public string ReleaseDate { get; set; } = string.Empty;
    public string Channel { get; set; } = "stable";
    public string InstallerFileName { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public List<string> ReleaseNotes { get; set; } = new();
}

public sealed class UpdateCheckResult
{
    public Version CurrentVersion { get; init; } = new(1, 0, 0);
    public Version? LatestVersion { get; init; }
    public bool IsUpdateAvailable => LatestVersion != null && LatestVersion > CurrentVersion;
    public UpdateManifest? Manifest { get; init; }
    public string? ResolvedInstallerPathOrUrl { get; init; }
    public string Message { get; init; } = string.Empty;
}

public static class UpdateService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public static Version GetCurrentAppVersion()
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        return ver != null ? new Version(ver.Major, ver.Minor, Math.Max(0, ver.Build)) : new Version(1, 0, 0);
    }

    /// <summary>
    /// Checks for updates from either:
    /// 1) An HTTPS JSON manifest URL (e.g. https://servidor/rotinabordados/update-manifest.json)
    /// 2) A local/network/USB folder containing update-manifest.json
    /// 3) Direct path to an update-manifest.json file
    /// </summary>
    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(string manifestSource)
    {
        var current = GetCurrentAppVersion();
        if (string.IsNullOrWhiteSpace(manifestSource))
        {
            return new UpdateCheckResult
            {
                CurrentVersion = current,
                Message = "Configure um endereço HTTPS ou pasta local/Pen USB contendo 'update-manifest.json'."
            };
        }

        string json;
        string? baseFolder = null;

        if (Uri.TryCreate(manifestSource, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            json = await Http.GetStringAsync(uri);
        }
        else
        {
            string filePath = Directory.Exists(manifestSource)
                ? Path.Combine(manifestSource, "update-manifest.json")
                : manifestSource;

            if (!File.Exists(filePath))
            {
                return new UpdateCheckResult
                {
                    CurrentVersion = current,
                    Message = $"Manifesto de atualização não encontrado em:\n{filePath}"
                };
            }

            baseFolder = Path.GetDirectoryName(filePath);
            json = await File.ReadAllTextAsync(filePath);
        }

        var manifest = JsonSerializer.Deserialize<UpdateManifest>(json, JsonOpts);
        if (manifest == null || !Version.TryParse(manifest.Version, out var latest))
        {
            return new UpdateCheckResult
            {
                CurrentVersion = current,
                Message = "O ficheiro update-manifest.json tem formato inválido."
            };
        }

        string? installerTarget = null;
        if (!string.IsNullOrWhiteSpace(manifest.DownloadUrl))
        {
            installerTarget = manifest.DownloadUrl;
        }
        else if (!string.IsNullOrWhiteSpace(baseFolder) && !string.IsNullOrWhiteSpace(manifest.InstallerFileName))
        {
            installerTarget = Path.Combine(baseFolder, manifest.InstallerFileName);
        }

        bool newer = latest > current;
        return new UpdateCheckResult
        {
            CurrentVersion = current,
            LatestVersion = latest,
            Manifest = manifest,
            ResolvedInstallerPathOrUrl = installerTarget,
            Message = newer
                ? $"Nova versão disponível: v{latest} (instalada: v{current})."
                : $"Já está na versão mais recente (v{current})."
        };
    }

    public static async Task<string> PrepareInstallerAndVerifyAsync(UpdateCheckResult result)
    {
        if (result.Manifest == null || string.IsNullOrWhiteSpace(result.ResolvedInstallerPathOrUrl))
            throw new InvalidOperationException("Nenhum ficheiro instalador especificado no manifesto.");

        string localExe;
        if (Uri.TryCreate(result.ResolvedInstallerPathOrUrl, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "RotinaBordados_Updates");
            Directory.CreateDirectory(tempDir);
            string fileName = string.IsNullOrWhiteSpace(result.Manifest.InstallerFileName)
                ? $"RotinaBordados_Setup_{result.Manifest.Version}.exe"
                : result.Manifest.InstallerFileName;
            localExe = Path.Combine(tempDir, fileName);

            using var stream = await Http.GetStreamAsync(uri);
            using var fs = File.Create(localExe);
            await stream.CopyToAsync(fs);
        }
        else
        {
            localExe = result.ResolvedInstallerPathOrUrl;
            if (!File.Exists(localExe))
                throw new FileNotFoundException($"Instalador não encontrado: {localExe}");
        }

        // Verify SHA-256 integrity checksum if provided in manifest
        if (!string.IsNullOrWhiteSpace(result.Manifest.Sha256))
        {
            string actual = ComputeSha256(localExe);
            if (!actual.Equals(result.Manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Falha na verificação de integridade SHA-256!\nEsperado: {result.Manifest.Sha256}\nObtido:   {actual}");
            }
        }

        return localExe;
    }

    public static string ComputeSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(sha.ComputeHash(stream));
    }

    public static void LaunchInstallerAndExit(string installerExePath)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = installerExePath,
            Arguments = "/CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
            UseShellExecute = true
        });
    }
}
