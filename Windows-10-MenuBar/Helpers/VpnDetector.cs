using System;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;

namespace Windows_10_MenuBar.Helpers;

public static class VpnDetector
{
    // "TUN"/"TAP" tam kelime olmalı: "Tunneling" (Teredo) VPN değildir.
    private static readonly Regex VpnName = new(
        @"VPN|WireGuard|Wintun|\bTAP\b|\bTUN\b|TAP-Windows",
        RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    public static bool IsVpn(string description, NetworkInterfaceType type)
        => type == NetworkInterfaceType.Ppp || VpnName.IsMatch(description);
}
