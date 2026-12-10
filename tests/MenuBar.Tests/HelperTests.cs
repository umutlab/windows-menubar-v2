using System.IO;
using System.Net.NetworkInformation;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Models;
using Xunit;

namespace MenuBar.Tests;

public class WifiProfileTests
{
    [Theory]
    [InlineData("Ev Agi")]
    [InlineData("a\" name=\"b")] // tırnak tek argüman içinde kalır, zararsız
    public void Accepts_ordinary_ssids(string ssid) => Assert.True(WifiProfile.CanForget(ssid));

    [Theory]
    [InlineData("*")]
    [InlineData("Ev*")]
    [InlineData("Ev?")]
    [InlineData("")]
    [InlineData("a\nb")]
    public void Rejects_wildcards_that_would_delete_other_profiles(string ssid)
        => Assert.False(WifiProfile.CanForget(ssid));

    [Fact]
    public void Passes_ssid_as_one_argument_to_system_netsh()
    {
        var info = WifiProfile.DeleteCommand("a\" name=\"b");

        Assert.True(Path.IsPathFullyQualified(info.FileName));
        Assert.Equal(new[] { "wlan", "delete", "profile", "name=a\" name=\"b" }, info.ArgumentList);
    }
}

public class TrustedUrlTests
{
    [Theory]
    [InlineData("https://genius.com/Queen-song-lyrics", true)]
    [InlineData("https://www.genius.com/x", true)]
    [InlineData("http://genius.com/x", false)]
    [InlineData("https://genius.com.evil.example/x", false)]
    [InlineData("https://evil.example/?u=genius.com", false)]
    [InlineData("file:///C:/genius.com", false)]
    public void Only_https_on_the_expected_host(string url, bool expected)
        => Assert.Equal(expected, TrustedUrl.IsHttpsOnHost(url, "genius.com"));
}

public class LrcParserTests
{
    [Fact]
    public void Reads_two_and_three_digit_fractions()
    {
        var lines = LrcParser.Parse("[00:01.50]bir\n[00:02.250]iki")!;

        Assert.Equal(TimeSpan.FromMilliseconds(1500), lines[0].Time);
        Assert.Equal(TimeSpan.FromMilliseconds(2250), lines[1].Time);
    }

    [Fact]
    public void Plain_text_gets_three_seconds_per_line()
    {
        var lines = LrcParser.Parse("bir\niki")!;

        Assert.Equal(TimeSpan.FromSeconds(3), lines[1].Time);
    }

    [Fact]
    public void Empty_text_has_no_lines() => Assert.Null(LrcParser.Parse(""));
}

public class PlaybackClockTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Playing_adds_time_since_the_player_reported()
        => Assert.Equal(TimeSpan.FromSeconds(35), PlaybackClock.Estimate(
            TimeSpan.FromSeconds(30), Now.AddSeconds(-5), true, TimeSpan.FromMinutes(3), Now));

    [Fact]
    public void Paused_keeps_the_reported_position()
        => Assert.Equal(TimeSpan.FromSeconds(30), PlaybackClock.Estimate(
            TimeSpan.FromSeconds(30), Now.AddSeconds(-5), false, TimeSpan.FromMinutes(3), Now));

    [Fact]
    public void Never_passes_the_end_of_the_track()
        => Assert.Equal(TimeSpan.FromSeconds(31), PlaybackClock.Estimate(
            TimeSpan.FromSeconds(30), Now.AddHours(-1), true, TimeSpan.FromSeconds(31), Now));

    [Fact]
    public void Ignores_a_player_that_never_set_the_report_time()
        => Assert.Equal(TimeSpan.FromSeconds(30), PlaybackClock.Estimate(
            TimeSpan.FromSeconds(30), default, true, TimeSpan.Zero, Now));
}

public class TurkishTextTests
{
    [Theory]
    [InlineData("İzmir", "izmir")]
    [InlineData("İstanbul", "istanbul")]
    [InlineData("Iğdır", "ığdır")]
    public void Matches_dotted_and_dotless_i(string shown, string stored)
    {
        Assert.True(TurkishText.AreSame(shown, stored));
        Assert.Equal(shown, TurkishText.ToTitle(stored));
    }
}

public class VpnDetectorTests
{
    [Theory]
    [InlineData("WireGuard Tunnel", NetworkInterfaceType.Unknown, true)]
    [InlineData("TAP-Windows Adapter V9", NetworkInterfaceType.Ethernet, true)]
    [InlineData("NordVPN Adapter", NetworkInterfaceType.Ethernet, true)]
    [InlineData("WAN link", NetworkInterfaceType.Ppp, true)]
    [InlineData("Teredo Tunneling Pseudo-Interface", NetworkInterfaceType.Tunnel, false)]
    [InlineData("Intel(R) Ethernet Connection", NetworkInterfaceType.Ethernet, false)]
    public void Does_not_mistake_tunneling_adapters_for_vpn(string description, NetworkInterfaceType type, bool expected)
        => Assert.Equal(expected, VpnDetector.IsVpn(description, type));
}

public class SettingsSanitizerTests
{
    [Fact]
    public void Clamps_values_from_a_hand_edited_file()
    {
        var s = new BarSettings
        {
            BarHeight = 5000, BarOpacity = 0, LightThemeStartHour = -3, DarkThemeStartHour = 99,
            CustomHexColor = "kırmızı", BarColor = "x", WeatherProvince = null!, MonitorProfilesJson = null!,
        };

        SettingsSanitizer.Sanitize(s);

        Assert.Equal(44, s.BarHeight);
        Assert.Equal(0.3, s.BarOpacity);
        Assert.Equal(0, s.LightThemeStartHour);
        Assert.Equal(23, s.DarkThemeStartHour);
        Assert.Equal("", s.CustomHexColor);
        Assert.Equal("#1A1A1A", s.BarColor);
        Assert.Equal("", s.WeatherProvince);
        Assert.Equal("[]", s.MonitorProfilesJson);
    }
}

public class MonitorProfileTests
{
    private static MonitorProfile Monitor(string name, int index, double left = 0, string? theme = null)
        => new() { DeviceName = name, MonitorIndex = index, ScreenLeft = left, CustomTheme = theme };

    [Fact]
    public void Renamed_monitor_still_gets_a_profile()
    {
        var saved = new[] { Monitor("DISPLAY1", 0), Monitor("DISPLAY2", 1, theme: "Ocean") };

        var result = MonitorProfiles.Merge(saved, new[] { Monitor("DISPLAY1", 0), Monitor("DISPLAY5", 1, 1920) });

        Assert.Equal(new[] { "DISPLAY1", "DISPLAY5" }, result.Select(p => p.DeviceName));
        Assert.Equal(1920, result[1].ScreenLeft);
    }

    [Fact]
    public void Custom_settings_follow_the_device_name_when_order_swaps()
    {
        var saved = new[] { Monitor("DISPLAY1", 0, theme: "Ocean"), Monitor("DISPLAY2", 1) };

        var result = MonitorProfiles.Merge(saved, new[] { Monitor("DISPLAY2", 0, -1080), Monitor("DISPLAY1", 1) });

        Assert.Null(result[0].CustomTheme);
        Assert.Equal(-1080, result[0].ScreenLeft);
        Assert.Equal("Ocean", result[1].CustomTheme);
    }

    [Fact]
    public void Corrupt_entries_are_ignored_and_values_clamped()
    {
        var bad = Monitor("DISPLAY1", 0);
        bad.CustomBarHeight = 9000;

        var result = MonitorProfiles.Merge(new MonitorProfile?[] { null, bad }, new[] { Monitor("DISPLAY1", 0) });

        Assert.Equal(44, result[0].CustomBarHeight);
    }
}

public class ReviewFindingTests
{
    [Fact]
    public void Non_ascii_digits_in_a_timestamp_do_not_throw()
        => Assert.NotNull(LrcParser.Parse("[١٢:٣٤]satır"));

    [Fact]
    public void Huge_lyrics_are_capped()
        => Assert.Equal(1000, LrcParser.Parse(string.Concat(Enumerable.Repeat("[00:01]a\n", 5000)))!.Count);

    [Theory]
    [InlineData("Istanbul", "istanbul")]
    [InlineData("Imamoğlu", "imamoğlu")]
    public void Locations_saved_on_a_non_turkish_system_still_match(string saved, string stored)
        => Assert.True(TurkishText.AreSame(saved, stored));
}

public class EnglishLocaleSaveTests
{
    [Theory]
    [InlineData("Istanbul", "İstanbul")]
    [InlineData("Izmir", "İzmir")]
    [InlineData("Imamoğlu", "İmamoğlu")]
    public void Names_saved_without_the_dot_still_match(string saved, string shown)
        => Assert.True(TurkishText.AreSame(saved, shown));
}
