using System.Text.Json.Serialization;

namespace VideoDownloader.App.Models;

/// <summary>Eklentiden (native host uzerinden) gelen indirme istegi.</summary>
public class DownloadRequest
{
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "page"; // hls | dash | file | page
    [JsonPropertyName("pageUrl")] public string PageUrl { get; set; } = "";
    [JsonPropertyName("pageTitle")] public string PageTitle { get; set; } = "";
    [JsonPropertyName("headers")] public RequestHeaders Headers { get; set; } = new();
}

public class RequestHeaders
{
    [JsonPropertyName("referer")] public string Referer { get; set; } = "";
    [JsonPropertyName("cookie")] public string Cookie { get; set; } = "";
    [JsonPropertyName("userAgent")] public string UserAgent { get; set; } = "";
}
