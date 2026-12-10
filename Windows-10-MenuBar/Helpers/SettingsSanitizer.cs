using System;
using System.Text.RegularExpressions;
using Windows_10_MenuBar.Models;

namespace Windows_10_MenuBar.Helpers;

/// <summary>settings.json elle bozulabilir; sınırlar ayar panelindeki slider'larla aynıdır.</summary>
public static class SettingsSanitizer
{
    private static readonly Regex HexColor = new(
        "^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$",
        RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    public static void Sanitize(BarSettings s)
    {
        s.BarHeight           = Clamp(s.BarHeight, 24, 44, 32);
        s.BarOpacity          = Clamp(s.BarOpacity, 0.3, 1, 0.92);
        s.WeatherOpacity      = Clamp(s.WeatherOpacity, 0, 1, 0.1);
        s.LightThemeStartHour = Math.Clamp(s.LightThemeStartHour, 0, 23);
        s.DarkThemeStartHour  = Math.Clamp(s.DarkThemeStartHour, 0, 23);
        s.LyricsOffsetMs      = Math.Clamp(s.LyricsOffsetMs, -10_000, 10_000);

        s.BarColor        = IsColor(s.BarColor) ? s.BarColor : "#1A1A1A";
        s.CustomHexColor  = IsColor(s.CustomHexColor) ? s.CustomHexColor : "";
        s.Theme               ??= "Dark";
        s.FontSizePreset      ??= "Medium";
        s.WeatherProvince     ??= "";
        s.WeatherDistrict     ??= "";
        s.MonitorProfilesJson ??= "[]";
    }

    public static bool IsColor(string? value) => value != null && HexColor.IsMatch(value);

    private static double Clamp(double value, double min, double max, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
