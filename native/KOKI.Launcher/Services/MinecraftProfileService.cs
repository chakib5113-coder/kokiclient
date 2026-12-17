using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CmlLib.Core.Auth;

namespace KOKI.Launcher;

public static class MinecraftProfileService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public static async Task<MinecraftProfileSnapshot> GetCurrentProfileAsync(
        MSession session, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(session.AccessToken))
            throw new InvalidOperationException("جلسة Microsoft لا تحتوي على رمز Minecraft صالح.");

        using var request = new HttpRequestMessage(
            HttpMethod.Get, "https://api.minecraftservices.com/minecraft/profile");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await Http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var profile = await response.Content.ReadFromJsonAsync<MinecraftProfileResponse>(
            cancellationToken: cancellationToken);

        if (profile is null || string.IsNullOrWhiteSpace(profile.Id) ||
            string.IsNullOrWhiteSpace(profile.Name))
            throw new InvalidDataException("لم يرجع خادم Minecraft ملف لاعب صالحًا.");

        var activeSkin = profile.Skins.FirstOrDefault(s =>
            string.Equals(s.State, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            ?? profile.Skins.FirstOrDefault();

        var uuid = Uri.EscapeDataString(profile.Id);
        return new MinecraftProfileSnapshot
        {
            Id = profile.Id,
            Name = profile.Name,
            SkinTextureUrl = activeSkin?.Url,
            SkinVariant = activeSkin?.Variant ?? "CLASSIC",
            BodyRenderUrl = $"https://crafatar.com/renders/body/{uuid}?overlay",
            HeadRenderUrl = $"https://crafatar.com/renders/head/{uuid}?overlay"
        };
    }
}

public sealed class MinecraftProfileResponse
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("skins")] public List<MinecraftSkinInfo> Skins { get; set; } = [];
}

public sealed class MinecraftSkinInfo
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("state")] public string? State { get; set; }
    [JsonPropertyName("url")] public string? Url { get; set; }
    [JsonPropertyName("variant")] public string? Variant { get; set; }
}

public sealed class MinecraftProfileSnapshot
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? SkinTextureUrl { get; set; }
    public string SkinVariant { get; set; } = "CLASSIC";
    public string BodyRenderUrl { get; set; } = "";
    public string HeadRenderUrl { get; set; } = "";
}
