using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Windows_10_MenuBar.Models;

namespace Windows_10_MenuBar.Helpers;

public static class LrcParser
{
    private const double PlainTextSecondsPerLine = 3.0;

    private const int MaxLines = 1000; // uzak sunucudan gelen metin UI'ı dondurmasın

    private static readonly Regex TimedLine = new(
        @"^\[([0-9]{2}):([0-9]{2})(?:\.([0-9]{1,3}))?\](.*)$",
        RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    /// <summary>LRC ([mm:ss.xx]) satırlarını okur; zaman damgası yoksa satır başına 3 saniye verir.</summary>
    public static List<LyricLine>? Parse(string? lyrics)
    {
        if (string.IsNullOrEmpty(lyrics)) return null;

        var lines = new List<LyricLine>();
        bool isTimed = false;

        foreach (var raw in lyrics.Split('\n'))
        {
            var match = TimedLine.Match(raw.Trim());
            if (!match.Success) continue;

            isTimed = true;
            var text = match.Groups[4].Value.Trim();
            if (text.Length == 0) continue;

            var fraction = match.Groups[3].Success
                ? double.Parse("0." + match.Groups[3].Value, CultureInfo.InvariantCulture)
                : 0;
            var seconds = int.Parse(match.Groups[1].Value) * 60 + int.Parse(match.Groups[2].Value) + fraction;
            lines.Add(new LyricLine { Time = TimeSpan.FromMilliseconds(Math.Round(seconds * 1000)), Text = text });
        }

        if (!isTimed) AddPlainLines(lyrics, lines);

        if (lines.Count > MaxLines) lines.RemoveRange(MaxLines, lines.Count - MaxLines);
        return lines.Count > 0 ? lines : null;
    }

    private static void AddPlainLines(string lyrics, List<LyricLine> lines)
    {
        var rows = lyrics.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < rows.Length; i++)
        {
            var text = rows[i].Trim();
            if (text.Length == 0 || text.Contains("bulunamadı") || text.Contains("yüklenemedi")) continue;
            lines.Add(new LyricLine { Time = TimeSpan.FromSeconds(i * PlainTextSecondsPerLine), Text = text });
        }
    }
}
