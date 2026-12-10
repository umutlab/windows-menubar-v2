using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.WiFi;
using Windows.Security.Credentials;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Models;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace Windows_10_MenuBar.Services;

public class NetworkState
{
    public bool IsWifiConnected { get; init; }
    public bool HasWifi         { get; init; }
    public bool IsEthernet      { get; init; }
    public string NetworkName   { get; init; } = string.Empty;
    public SymbolRegular Icon   { get; init; } = SymbolRegular.WifiOff24;
}

public class NetworkService
{
    internal const string OpenWarning = "Açık ağ! Tekrar tıkla";

    // ── Wi-Fi loop ───────────────────────────────────────────────────────────

    public async Task RunLoopAsync(
        ObservableCollection<WifiInfo> networks,
        Func<NetworkState, Task> onStateChanged,
        CancellationToken ct = default)
    {
        try
        {
            var access = await WiFiAdapter.RequestAccessAsync().AsTask(ct);
            if (access != WiFiAccessStatus.Allowed) return;

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var adapters = await WiFiAdapter.FindAllAdaptersAsync().AsTask(ct);

                    if (adapters.Count == 0)
                    {
                        bool hasNet = NetworkInterface.GetIsNetworkAvailable();
                        await onStateChanged(new NetworkState
                        {
                            HasWifi     = false,
                            IsEthernet  = hasNet,
                            NetworkName = hasNet ? "Ethernet" : "Bağlantı Yok",
                            Icon        = hasNet ? SymbolRegular.Desktop24 : SymbolRegular.Globe24,
                        });
                    }
                    else
                    {
                        var adapter = adapters[0];
                        // Tarama başarısız olsa da bağlantı durumu güncellensin
                        try { await adapter.ScanAsync().AsTask(ct); }
                        catch (Exception ex) when (ex is not OperationCanceledException) { Log.Error("wifi tarama", ex); }

                        var available = adapter.NetworkReport.AvailableNetworks;
                        var connected = await adapter.NetworkAdapter.GetConnectedProfileAsync().AsTask(ct);
                        bool hasNet   = NetworkInterface.GetIsNetworkAvailable();

                        await onStateChanged(BuildState(available, connected, hasNet));
                        UpdateNetworkList(networks, available, connected);
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { Log.Error("wifi döngüsü", ex); }

                try { await Task.Delay(10000, ct); } catch (OperationCanceledException) { break; }  // 5s → 10s
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.Error("wifi", ex); }
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    public async Task SelectAsync(WifiInfo info, ObservableCollection<WifiInfo> all)
    {
        if (info == null || info.IsConnected) return;

        if (info.IsPasswordPromptVisible)
        {
            info.IsPasswordPromptVisible = false;
            info.StatusText = string.Empty;
            return;
        }

        bool confirmedOpen = info.StatusText == OpenWarning;
        foreach (var n in all)
        {
            n.IsPasswordPromptVisible = false;
            if (n.StatusText is "Şifre Gerekli" or OpenWarning) n.StatusText = string.Empty;
        }

        bool isOpen = false;
        try
        {
            var adapters = await WiFiAdapter.FindAllAdaptersAsync();
            if (adapters.Count == 0) return;

            var network = FindNetwork(adapters[0], info.Ssid);
            if (network == null) { info.StatusText = "Ağ bulunamadı"; return; }

            isOpen = IsOpen(network);
            // Tanıdık adlı sahte açık ağa tek tıkla bağlanılmasın
            if (isOpen && !confirmedOpen) { info.StatusText = OpenWarning; return; }

            info.StatusText = "Bağlanıyor...";
            var result = await adapters[0].ConnectAsync(
                network, isOpen ? WiFiReconnectionKind.Manual : WiFiReconnectionKind.Automatic);
            if (result.ConnectionStatus == WiFiConnectionStatus.Success)
            {
                info.StatusText = "Bağlı";
                return;
            }
        }
        catch (Exception ex) { Log.Error("wifi bağlantı", ex); }

        if (isOpen) { info.StatusText = "Bağlanamadı"; return; }
        info.IsPasswordPromptVisible = true;
        info.StatusText = "Şifre Gerekli";
    }

    public async Task ConnectWithPasswordAsync(WifiInfo? info, string password)
    {
        if (info == null || string.IsNullOrWhiteSpace(password)) return;
        info.StatusText = "Bağlanıyor...";
        try
        {
            var adapters = await WiFiAdapter.FindAllAdaptersAsync();
            var network = adapters.Count == 0 ? null : FindNetwork(adapters[0], info.Ssid);
            if (network == null) { info.StatusText = "Ağ bulunamadı"; return; }

            var cred   = new PasswordCredential { Password = password };
            var result = await adapters[0].ConnectAsync(network, WiFiReconnectionKind.Automatic, cred);

            info.StatusText = result.ConnectionStatus switch
            {
                WiFiConnectionStatus.Success           => "Bağlı",
                WiFiConnectionStatus.InvalidCredential => "Hatalı Şifre",
                _                                      => "Bağlanamadı",
            };
            if (result.ConnectionStatus == WiFiConnectionStatus.Success) info.IsPasswordPromptVisible = false;
        }
        catch (Exception ex) { Log.Error("wifi parola ile bağlantı", ex); info.StatusText = "Hata"; }
    }

    // Aynı adda birden çok yayın varsa şifreli olanı seç
    private static WiFiAvailableNetwork? FindNetwork(WiFiAdapter adapter, string ssid)
        => adapter.NetworkReport.AvailableNetworks
            .Where(n => n.Ssid == ssid)
            .OrderBy(n => IsOpen(n) ? 1 : 0)
            .FirstOrDefault();

    private static bool IsOpen(WiFiAvailableNetwork network)
        => network.SecuritySettings.NetworkAuthenticationType
           == Windows.Networking.Connectivity.NetworkAuthenticationType.Open80211;

    public async Task ForgetAsync(WifiInfo info)
    {
        if (info == null) return;
        if (!WifiProfile.CanForget(info.Ssid)) { info.StatusText = "Unutulamadı"; return; }
        try
        {
            using var p = Process.Start(WifiProfile.DeleteCommand(info.Ssid));
            if (p == null) { info.StatusText = "Unutulamadı"; return; }
            await p.WaitForExitAsync();
            if (p.ExitCode != 0) { info.StatusText = "Unutulamadı"; return; }

            info.IsPasswordPromptVisible = false;
            if (info.IsConnected) await DisconnectAsync(info);
            info.StatusText = "Unutuldu"; // DisconnectAsync yazıyı temizliyor
        }
        catch (Exception ex) { Log.Error("wifi unutma", ex); info.StatusText = "Unutulamadı"; }
    }

    public async Task DisconnectAsync(WifiInfo info)
    {
        if (info == null || !info.IsConnected) return;
        try
        {
            var adapters = await WiFiAdapter.FindAllAdaptersAsync();
            if (adapters.Count > 0) adapters[0].Disconnect();
            info.IsConnected = false;
            info.StatusText  = string.Empty;
        }
        catch (Exception ex) { Log.Error("wifi bağlantı kesme", ex); info.StatusText = "Kesilemedi"; }
    }

    // ── Private helpers ──────────────────────────────────────────────────────

    private static NetworkState BuildState(
        IReadOnlyList<WiFiAvailableNetwork> available,
        Windows.Networking.Connectivity.ConnectionProfile? connected,
        bool hasNet)
    {
        if (!hasNet)
            return new NetworkState { HasWifi = true, NetworkName = "Bağlantı Yok", Icon = SymbolRegular.WifiOff24 };

        if (connected != null)
        {
            var cn  = available.FirstOrDefault(n => n.Ssid == connected.ProfileName);
            int bars = cn?.SignalBars ?? 4;
            return new NetworkState
            {
                HasWifi = true, IsWifiConnected = true,
                NetworkName = connected.ProfileName ?? "Wi-Fi",
                Icon = bars >= 4 ? SymbolRegular.Wifi424
                     : bars == 3 ? SymbolRegular.Wifi324
                     : bars == 2 ? SymbolRegular.Wifi224
                     : SymbolRegular.Wifi124,
            };
        }

        return new NetworkState
        {
            HasWifi = true, IsEthernet = hasNet,
            NetworkName = hasNet ? "Ethernet" : "Bağlantı Yok",
            Icon = hasNet ? SymbolRegular.Desktop24 : SymbolRegular.WifiOff24,
        };
    }

    private static void UpdateNetworkList(
        ObservableCollection<WifiInfo> list,
        IReadOnlyList<WiFiAvailableNetwork> incoming,
        Windows.Networking.Connectivity.ConnectionProfile? connected)
    {
        var sorted = incoming.OrderByDescending(n => n.NetworkRssiInDecibelMilliwatts).ToList();

        // Remove stale
        foreach (var old in list.Where(n => sorted.All(i => i.Ssid != n.Ssid)).ToList())
            list.Remove(old);

        // Add / update
        foreach (var net in sorted)
        {
            bool isConn  = connected?.ProfileName == net.Ssid;
            var existing = list.FirstOrDefault(n => n.Ssid == net.Ssid);
            if (existing != null)
            {
                existing.SignalStrength = net.SignalBars;
                existing.IsConnected   = isConn;
                if (isConn) existing.StatusText = "Bağlı";
                else if (existing.StatusText == "Bağlı") existing.StatusText = string.Empty;
            }
            else
            {
                list.Add(new WifiInfo
                {
                    Ssid           = net.Ssid,
                    SignalStrength = net.SignalBars,
                    IsConnected    = isConn,
                    StatusText     = isConn ? "Bağlı" : string.Empty,
                });
            }
        }
    }
}
