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
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "KOKI-CLIENT/2.0 (+https://github.com/chakib5113-coder/kokiclient)");
        return client;
    }

    public static async Task<IReadOnlyList<ModrinthProject>> SearchProjectsAsync(
        string query, string gameVersion, string projectType,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("اكتب كلمة للبحث.", nameof(query));
        if (query.Trim().Length > 80)
            throw new ArgumentException("عبارة البحث طويلة جدًا.", nameof(query));

        var allowedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "mod", "shader", "resourcepack" };
        if (!allowedTypes.Contains(projectType))
            throw new ArgumentOutOfRangeException(nameof(projectType));

        var facets = new List<string[]>
        {
            new[] { $"project_type:{projectType}" },
            new[] { $"versions:{gameVersion}" }
        };
        if (string.Equals(projectType, "mod", StringComparison.OrdinalIgnoreCase))
            facets.Add(new[] { "categories:fabric" });

        var facetText = Uri.EscapeDataString(JsonSerializer.Serialize(facets));
        var queryText = Uri.EscapeDataString(query.Trim());
        var url = $"https://api.modrinth.com/v2/search?query={queryText}&facets={facetText}&limit=24&index=downloads";

        using var response = await Http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ModrinthSearchResponse>(
            cancellationToken: cancellationToken);
        return result?.Hits ?? [];
    }

    public static async Task<string> InstallLatestCompatibleAsync(
        ModrinthProject project, string gameVersion, string projectType,
        string destinationDirectory, IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(project.ProjectId) ||
            !project.ProjectId.All(char.IsLetterOrDigit))
            throw new InvalidDataException("معرّف مشروع Modrinth غير صالح.");

        var allowedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "mod", "shader", "resourcepack" };
        if (!allowedTypes.Contains(projectType))
            throw new ArgumentOutOfRangeException(nameof(projectType));

        var gameVersions = Uri.EscapeDataString(JsonSerializer.Serialize(new[] { gameVersion }));
        var versionUrl = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(project.ProjectId)}/version?game_versions={gameVersions}";
        if (string.Equals(projectType, "mod", StringComparison.OrdinalIgnoreCase))
        {
            var loaders = Uri.EscapeDataString(JsonSerializer.Serialize(new[] { "fabric" }));
            versionUrl += $"&loaders={loaders}";
        }

        progress?.Report("جلب أحدث إصدار متوافق من Modrinth...");
        using var versionResponse = await Http.GetAsync(versionUrl, cancellationToken);
        versionResponse.EnsureSuccessStatusCode();
        var versions = await versionResponse.Content.ReadFromJsonAsync<List<ModrinthVersion>>(
            cancellationToken: cancellationToken) ?? [];

        var compatibleVersion = versions.OrderByDescending(v => v.DatePublished).FirstOrDefault();
        if (compatibleVersion is null)
            throw new InvalidOperationException($"لا يوجد إصدار متوافق مع Minecraft {gameVersion}.");

        var file = compatibleVersion.Files.FirstOrDefault(f => f.Primary)
            ?? compatibleVersion.Files.FirstOrDefault();
        if (file is null || string.IsNullOrWhiteSpace(file.Url) ||
            string.IsNullOrWhiteSpace(file.Filename))
            throw new InvalidOperationException("لم يعثر Modrinth على ملف تنزيل صالح.");

        if (!Uri.TryCreate(file.Url, UriKind.Absolute, out var downloadUri) ||
            downloadUri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(downloadUri.Host, "cdn.modrinth.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("رابط التنزيل ليس من خادم Modrinth الرسمي.");

        if (file.Hashes is null ||
            !file.Hashes.TryGetValue("sha512", out var expectedHash) ||
            string.IsNullOrWhiteSpace(expectedHash) || expectedHash.Length != 128)
            throw new InvalidOperationException("الملف لا يحتوي على بصمة SHA-512 صالحة.");

        var safeFileName = Path.GetFileName(file.Filename);
        var extension = string.Equals(projectType, "mod", StringComparison.OrdinalIgnoreCase) ? ".jar" : ".zip";
        if (!safeFileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"امتداد الملف غير صالح. المطلوب {extension}.");

        Directory.CreateDirectory(destinationDirectory);
        var destination = Path.Combine(destinationDirectory, safeFileName);
        var temporary = destination + ".download";
        try
        {
            progress?.Report($"تنزيل {safeFileName}...");
            using var download = await Http.GetAsync(
                downloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            download.EnsureSuccessStatusCode();

            const long maximumFileSize = 300L * 1024 * 1024;
            if (download.Content.Headers.ContentLength is long size && size > maximumFileSize)
                throw new InvalidDataException("حجم الملف يتجاوز حد KOKI البالغ 300 MB.");

            await using (var source = await download.Content.ReadAsStreamAsync(cancellationToken))
            await using (var target = new FileStream(
                temporary, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long totalBytes = 0;
                int count;
                while ((count = await source.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    totalBytes += count;
                    if (totalBytes > maximumFileSize)
                        throw new InvalidDataException("توقف التنزيل لأن الملف تجاوز 300 MB.");
                    await target.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                }
                await target.FlushAsync(cancellationToken);
            }

            progress?.Report("التحقق من بصمة SHA-512...");
            await using var verify = File.OpenRead(temporary);
            var actualHash = await SHA512.HashDataAsync(verify, cancellationToken);
            if (!CryptographicOperations.FixedTimeEquals(actualHash, Convert.FromHexString(expectedHash)))
                throw new InvalidDataException("فشل التحقق من SHA-512، لم يتم تثبيت الملف.");

            File.Move(temporary, destination, overwrite: true);
            progress?.Report($"تم التثبيت: {safeFileName}");
            return destination;
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    /// <summary>
    /// Installs a curated Fabric performance preset from Modrinth.
    /// Each project is resolved by its exact slug and must have a release for the selected game version.
    /// Every downloaded file is SHA-512 verified by InstallLatestCompatibleAsync.
    /// </summary>
    public static async Task<PerformancePresetInstallResult> InstallPerformancePresetAsync(
        string gameVersion,
        string destinationDirectory,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var preset = new (string Name, string Slug)[]
        {
            ("Fabric API", "fabric-api"),
            ("Sodium", "sodium"),
            ("Lithium", "lithium"),
            ("FerriteCore", "ferrite-core"),
            ("Entity Culling", "entityculling"),
            ("ImmediatelyFast", "immediatelyfast")
        };

        var result = new PerformancePresetInstallResult();
        foreach (var item in preset)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"التحقق من {item.Name} لإصدار Minecraft {gameVersion}...");

            try
            {
                var projectUrl = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(item.Slug)}";
                using var projectResponse = await Http.GetAsync(projectUrl, cancellationToken);
                if (projectResponse.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    result.Skipped.Add($"{item.Name}: المشروع غير متاح.");
                    continue;
                }

                projectResponse.EnsureSuccessStatusCode();
                var details = await projectResponse.Content.ReadFromJsonAsync<ModrinthProjectDetails>(
                    cancellationToken: cancellationToken);
                if (details is null || string.IsNullOrWhiteSpace(details.Id))
                {
                    result.Skipped.Add($"{item.Name}: بيانات المشروع غير مكتملة.");
                    continue;
                }

                var project = new ModrinthProject
                {
                    ProjectId = details.Id,
                    Slug = details.Slug ?? item.Slug,
                    Title = details.Title ?? item.Name,
                    Description = details.Description ?? "",
                    Downloads = details.Downloads,
                    IconUrl = details.IconUrl
                };

                var installedPath = await InstallLatestCompatibleAsync(
                    project, gameVersion, "mod", destinationDirectory, progress, cancellationToken);
                result.Installed.Add($"{item.Name} ({Path.GetFileName(installedPath)})");
            }
            catch (InvalidOperationException ex)
            {
                result.Skipped.Add($"{item.Name}: {ex.Message}");
            }
            catch (HttpRequestException ex)
            {
                result.Skipped.Add($"{item.Name}: تعذر الاتصال ({ex.Message})");
            }
        }

        return result;
    }

}


public sealed class ModrinthProjectDetails
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("slug")] public string? Slug { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("downloads")] public long Downloads { get; set; }
    [JsonPropertyName("icon_url")] public string? IconUrl { get; set; }
}

public sealed class PerformancePresetInstallResult
{
    public List<string> Installed { get; set; } = [];
    public List<string> Skipped { get; set; } = [];
}

public sealed class ModrinthSearchResponse
{
    [JsonPropertyName("hits")]
    public List<ModrinthProject> Hits { get; set; } = [];
}

public sealed class ModrinthProject
{
    [JsonPropertyName("project_id")] public string ProjectId { get; set; } = "";
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("downloads")] public long Downloads { get; set; }
    [JsonPropertyName("icon_url")] public string? IconUrl { get; set; }
    [JsonPropertyName("author")] public string? Author { get; set; }
    [JsonPropertyName("categories")] public List<string> Categories { get; set; } = [];
}

public sealed class ModrinthVersion
{
    [JsonPropertyName("version_number")] public string VersionNumber { get; set; } = "";
    [JsonPropertyName("date_published")] public DateTimeOffset DatePublished { get; set; }
    [JsonPropertyName("files")] public List<ModrinthFile> Files { get; set; } = [];
}

public sealed class ModrinthFile
{
    [JsonPropertyName("filename")] public string Filename { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("primary")] public bool Primary { get; set; }
    [JsonPropertyName("hashes")] public Dictionary<string, string> Hashes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
