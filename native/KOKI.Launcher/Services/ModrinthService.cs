using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KOKI.Launcher;

public static class ModrinthService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(3)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "KOKI-CLIENT/2.0 (+https://github.com/chakib5113-coder/kokiclient)");
        return client;
    }

    public static async Task<IReadOnlyList<ModrinthProject>> SearchFabricModsAsync(
        string query,
        string gameVersion,
        CancellationToken cancellationToken = default)
    {
        var facets = new[]
        {
            new[] { "project_type:mod" },
            new[] { $"versions:{gameVersion}" },
            new[] { "categories:fabric" }
        };

        var facetText = Uri.EscapeDataString(JsonSerializer.Serialize(facets));
        var cleanQuery = query.Trim();
        if (cleanQuery.Length > 80)
            throw new ArgumentException("عبارة البحث طويلة جدًا.", nameof(query));

        var queryText = Uri.EscapeDataString(cleanQuery);
        var url = $"https://api.modrinth.com/v2/search?query={queryText}&facets={facetText}&limit=20&index=relevance";

        using var response = await Http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<ModrinthSearchResponse>(
            cancellationToken: cancellationToken);

        return result?.Hits ?? [];
    }

    public static async Task<string> InstallLatestCompatibleAsync(
        ModrinthProject project,
        string gameVersion,
        string modsDirectory,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(project.ProjectId) ||
            !project.ProjectId.All(ch => char.IsLetterOrDigit(ch)))
            throw new InvalidDataException("معرّف مشروع Modrinth غير صالح.");

        var filters = new
        {
            game_versions = new[] { gameVersion },
            loaders = new[] { "fabric" }
        };

        var gameVersions = Uri.EscapeDataString(JsonSerializer.Serialize(filters.game_versions));
        var loaders = Uri.EscapeDataString(JsonSerializer.Serialize(filters.loaders));
        var versionUrl =
            $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(project.ProjectId)}/version?game_versions={gameVersions}&loaders={loaders}";

        progress?.Report("جلب إصدار المود المتوافق...");
        using var versionResponse = await Http.GetAsync(versionUrl, cancellationToken);
        versionResponse.EnsureSuccessStatusCode();

        var versions = await versionResponse.Content.ReadFromJsonAsync<List<ModrinthVersion>>(
            cancellationToken: cancellationToken) ?? [];

        var compatibleVersion = versions
            .OrderByDescending(v => v.DatePublished)
            .FirstOrDefault();

        if (compatibleVersion is null)
            throw new InvalidOperationException(
                $"لا يوجد إصدار Fabric متوافق مع Minecraft {gameVersion} لهذا المود.");

        var file = compatibleVersion.Files
            .FirstOrDefault(f => f.Primary)
            ?? compatibleVersion.Files.FirstOrDefault();

        if (file is null || string.IsNullOrWhiteSpace(file.Url) ||
            string.IsNullOrWhiteSpace(file.Filename))
            throw new InvalidOperationException("لم يعثر Modrinth على ملف تنزيل صالح لهذا الإصدار.");

        if (!Uri.TryCreate(file.Url, UriKind.Absolute, out var downloadUri) ||
            downloadUri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(downloadUri.Host, "cdn.modrinth.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("رابط تنزيل المود ليس من خادم Modrinth الرسمي.");

        if (file.Hashes is null ||
            !file.Hashes.TryGetValue("sha512", out var expectedHash) ||
            string.IsNullOrWhiteSpace(expectedHash) ||
            expectedHash.Length != 128)
            throw new InvalidOperationException("ملف المود لا يحتوي على بصمة SHA-512 صالحة للتحقق.");

        var safeFileName = Path.GetFileName(file.Filename);
        if (string.IsNullOrWhiteSpace(safeFileName) ||
            !safeFileName.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("امتداد ملف المود غير صالح.");

        Directory.CreateDirectory(modsDirectory);
        var destination = Path.Combine(modsDirectory, safeFileName);
        var temporary = destination + ".download";

        try
        {
            progress?.Report($"تنزيل {safeFileName}...");
            using var download = await Http.GetAsync(
                downloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            download.EnsureSuccessStatusCode();

            const long maximumModSize = 200L * 1024 * 1024;
            if (download.Content.Headers.ContentLength is long contentLength &&
                contentLength > maximumModSize)
                throw new InvalidDataException("حجم ملف المود يتجاوز حد KOKI البالغ 200 MB.");

            await using (var source = await download.Content.ReadAsStreamAsync(cancellationToken))
            await using (var target = new FileStream(
                temporary, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long totalBytes = 0;
                int bytesRead;
                while ((bytesRead = await source.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    totalBytes += bytesRead;
                    if (totalBytes > maximumModSize)
                        throw new InvalidDataException("توقف التنزيل لأن ملف المود تجاوز حد 200 MB.");

                    await target.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                }
                await target.FlushAsync(cancellationToken);
            }

            progress?.Report("التحقق من سلامة الملف...");
            await using var verifyStream = File.OpenRead(temporary);
            var actualHash = Convert.ToHexString(
                await SHA512.HashDataAsync(verifyStream, cancellationToken)).ToLowerInvariant();

            if (!CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(actualHash),
                Convert.FromHexString(expectedHash)))
                throw new InvalidDataException("فشل التحقق من SHA-512؛ لم يتم تثبيت الملف.");

            File.Move(temporary, destination, overwrite: true);
            progress?.Report($"تم تثبيت {safeFileName} بنجاح.");
            return destination;
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}

public sealed class ModrinthSearchResponse
{
    [JsonPropertyName("hits")]
    public List<ModrinthProject> Hits { get; set; } = [];
}

public sealed class ModrinthProject
{
    [JsonPropertyName("project_id")]
    public string ProjectId { get; set; } = "";

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("downloads")]
    public long Downloads { get; set; }

    [JsonPropertyName("icon_url")]
    public string? IconUrl { get; set; }
}

public sealed class ModrinthVersion
{
    [JsonPropertyName("version_number")]
    public string VersionNumber { get; set; } = "";

    [JsonPropertyName("date_published")]
    public DateTimeOffset DatePublished { get; set; }

    [JsonPropertyName("files")]
    public List<ModrinthFile> Files { get; set; } = [];
}

public sealed class ModrinthFile
{
    [JsonPropertyName("filename")]
    public string Filename { get; set; } = "";

    [JsonPropertyName("url")]
    public string Url { get; set; } = "";

    [JsonPropertyName("primary")]
    public bool Primary { get; set; }

    [JsonPropertyName("hashes")]
    public Dictionary<string, string> Hashes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
