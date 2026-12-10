using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Windows_10_MenuBar.Helpers;

/// <summary>
/// SSID yakındaki herhangi biri tarafından belirlenir; netsh'e güvenilmeyen girdi olarak verilir.
/// </summary>
public static class WifiProfile
{
    /// <summary>netsh '*' ve '?' karakterlerini joker sayar; bunlar başka profilleri de siler.</summary>
    public static bool CanForget(string? ssid)
        => !string.IsNullOrEmpty(ssid) && !ssid.Any(c => c is '*' or '?' || char.IsControl(c));

    public static ProcessStartInfo DeleteCommand(string ssid)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow  = true,
        };
        foreach (var arg in new[] { "wlan", "delete", "profile", $"name={ssid}" })
            info.ArgumentList.Add(arg);
        return info;
    }
}
