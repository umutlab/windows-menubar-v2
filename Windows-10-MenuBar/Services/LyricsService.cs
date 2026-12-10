using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Models;

namespace Windows_10_MenuBar.Services;

/// <summary>
/// Şarkı sözlerini çeker ve cache'ler.
/// Genius API kullanır - API key gerekmeden public scraping.
/// </summary>
public class LyricsService
{
    private static readonly HttpClient _http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 5 * 1024 * 1024, // dev yanıtlar belleği doldurmasın
        };
        client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
        return client;
    }

    // Cache: "Artist - Title" -> LyricsInfo
    private readonly Dictionary<string, LyricsInfo> _cache = new();
    private readonly TimeSpan _cacheExpiration = TimeSpan.FromHours(24);
    private readonly TimeSpan _notFoundExpiration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Şarkı sözlerini al (cache'den veya API'den)
    /// </summary>
    public async Task<LyricsInfo?> GetLyricsAsync(string artist, string title)
    {
        if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(title))
            return null;

        var cacheKey = $"{artist} - {title}".ToLowerInvariant();

        // Cache kontrolü
        if (_cache.TryGetValue(cacheKey, out var cached))
        {
            if (DateTime.Now - cached.CachedAt < (cached.IsAvailable ? _cacheExpiration : _notFoundExpiration))
                return cached;
            
            _cache.Remove(cacheKey);
        }

        // Yeni fetch
        // "Bulunamadı" da cache'lenir; yoksa medya her saniye yeniden istek attırır
        var lyrics = await FetchLyricsAsync(artist, title) ?? new LyricsInfo
        {
            Artist = artist,
            Title = title,
            Lyrics = "Şarkı sözleri bulunamadı 😔",
            IsAvailable = false
        };

        lyrics.CachedAt = DateTime.Now;
        lyrics.SyncedLyrics = lyrics.IsAvailable ? LrcParser.Parse(lyrics.Lyrics) : null;
        _cache[cacheKey] = lyrics;

        return lyrics;
    }

    /// <summary>
    /// Cache'i temizle
    /// </summary>
    public void ClearCache() => _cache.Clear();

    // ── Private Methods ───────────────────────────────────────────────────────

    private async Task<LyricsInfo?> FetchLyricsAsync(string artist, string title)
    {
        try
        {
            // 1. LRCLIB (en iyi quality)
            var lrcLyrics = await FetchLrcLibAsync(artist, title);
            if (lrcLyrics != null)
            {
                System.Diagnostics.Debug.WriteLine($"Lyrics found: LRCLIB - {artist} - {title}");
                return lrcLyrics;
            }

            // 2. Genius (fallback - text only)
            System.Diagnostics.Debug.WriteLine($"Trying Genius fallback for {artist} - {title}");
            return await FetchGeniusLyricsAsync(artist, title);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Lyrics fetch error: {ex.Message}");
            return new LyricsInfo
            {
                Artist = artist,
                Title = title,
                Lyrics = "Şarkı sözleri yüklenirken hata oluştu",
                IsAvailable = false
            };
        }
    }

    /// <summary>
    /// LRCLIB API - en popüler LRC source
    /// </summary>
    private async Task<LyricsInfo?> FetchLrcLibAsync(string artist, string title)
    {
        try
        {
            var artistEncoded = Uri.EscapeDataString(artist);
            var titleEncoded = Uri.EscapeDataString(title);
            var url = $"https://lrclib.net/api/get?artist_name={artistEncoded}&track_name={titleEncoded}";
            
            var response = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            // Senkronize lyrics var mı?
            if (root.TryGetProperty("syncedLyrics", out var syncedLyrics) && 
                syncedLyrics.ValueKind != JsonValueKind.Null)
            {
                var lrcText = syncedLyrics.GetString();
                if (!string.IsNullOrEmpty(lrcText))
                {
                    return new LyricsInfo
                    {
                        Artist = artist,
                        Title = title,
                        Lyrics = lrcText,
                        IsAvailable = true
                    };
                }
            }

            // Plain lyrics varsa onu kullan
            if (root.TryGetProperty("plainLyrics", out var plainLyrics) && 
                plainLyrics.ValueKind != JsonValueKind.Null)
            {
                var text = plainLyrics.GetString();
                if (!string.IsNullOrEmpty(text))
                {
                    return new LyricsInfo
                    {
                        Artist = artist,
                        Title = title,
                        Lyrics = text,
                        IsAvailable = true
                    };
                }
            }
        }
        catch { }
        
        return null;
    }

    /// <summary>
    /// Genius fallback - text only
    /// </summary>
    private async Task<LyricsInfo?> FetchGeniusLyricsAsync(string artist, string title)
    {
        try
        {
            var searchUrl = BuildGeniusSearchUrl(artist, title);
            var searchResponse = await _http.GetStringAsync(searchUrl);
            
            var geniusUrl = ExtractGeniusUrl(searchResponse);
            if (string.IsNullOrEmpty(geniusUrl))
            {
                return new LyricsInfo
                {
                    Artist = artist,
                    Title = title,
                    Lyrics = "Şarkı sözleri bulunamadı 😔",
                    IsAvailable = false
                };
            }

            var pageHtml = await _http.GetStringAsync(geniusUrl);
            var lyrics = ExtractLyricsFromHtml(pageHtml);
            var albumArt = ExtractAlbumArtFromHtml(pageHtml);

            return new LyricsInfo
            {
                Artist = artist,
                Title = title,
                Lyrics = lyrics ?? "Şarkı sözleri yüklenemedi",
                AlbumArtUrl = albumArt ?? string.Empty,
                IsAvailable = !string.IsNullOrEmpty(lyrics)
            };
        }
        catch
        {
            return null;
        }
    }

    private string BuildGeniusSearchUrl(string artist, string title)
    {
        // Genius public search (API key gerektirmez)
        var query = Uri.EscapeDataString($"{artist} {title}");
        return $"https://genius.com/api/search/multi?per_page=5&q={query}";
    }

    private string? ExtractGeniusUrl(string jsonResponse)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonResponse);
            var sections = doc.RootElement
                .GetProperty("response")
                .GetProperty("sections");

            foreach (var section in sections.EnumerateArray())
            {
                if (!section.TryGetProperty("hits", out var hits))
                    continue;

                foreach (var hit in hits.EnumerateArray())
                {
                    if (!hit.TryGetProperty("result", out var result))
                        continue;

                    if (!result.TryGetProperty("url", out var url))
                        continue;

                    var urlString = url.GetString();
                    if (TrustedUrl.IsHttpsOnHost(urlString, "genius.com"))
                        return urlString;
                }
            }
        }
        catch { }

        return null;
    }

    private string? ExtractLyricsFromHtml(string html)
    {
        try
        {
            // Genius HTML'inden lyrics div'ini bul
            // Lyrics genellikle data-lyrics-container="true" attribute'una sahip div'lerde
            var lyricsPattern = @"<div[^>]*data-lyrics-container=""true""[^>]*>(.*?)</div>";
            var matches = Regex.Matches(html, lyricsPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));

            if (matches.Count == 0)
                return null;

            var lyrics = string.Join("\n\n", matches.Select(m => m.Groups[1].Value));

            // HTML tag'lerini temizle
            lyrics = Regex.Replace(lyrics, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            lyrics = Regex.Replace(lyrics, @"<[^>]+>", "");
            lyrics = System.Net.WebUtility.HtmlDecode(lyrics);
            lyrics = lyrics.Trim();

            return string.IsNullOrWhiteSpace(lyrics) ? null : lyrics;
        }
        catch
        {
            return null;
        }
    }

    private string? ExtractAlbumArtFromHtml(string html)
    {
        try
        {
            // Album art genellikle meta property="og:image" içinde
            var match = Regex.Match(html, @"<meta\s+property=""og:image""\s+content=""([^""]+)""", RegexOptions.IgnoreCase);
            if (match.Success)
                return match.Groups[1].Value;

            // Alternatif: song_art_image_url
            match = Regex.Match(html, @"""song_art_image_url""\s*:\s*""([^""]+)""", RegexOptions.IgnoreCase);
            if (match.Success)
                return match.Groups[1].Value;
        }
        catch { }

        return null;
    }

    /// <summary>
    /// Cache boyutunu döndür (test/debug için)
    /// </summary>
    public int GetCacheSize() => _cache.Count;
}
