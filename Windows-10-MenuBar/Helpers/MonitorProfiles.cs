using System;
using System.Collections.Generic;
using System.Linq;
using Windows_10_MenuBar.Models;

namespace Windows_10_MenuBar.Helpers;

public static class MonitorProfiles
{
    /// <summary>
    /// Bağlı her monitör için bir profil döndürür; kayıtlı özel ayarlar yalnızca cihaz adıyla taşınır.
    /// Sıra numarası eşleştirmede kullanılmaz: dock takınca monitörler yer değiştirir.
    /// </summary>
    public static List<MonitorProfile> Merge(
        IEnumerable<MonitorProfile?> saved, IEnumerable<MonitorProfile> connected)
    {
        var known = saved.Where(p => p != null).Select(p => p!).ToList();

        return connected.Select(monitor =>
        {
            var old = known.FirstOrDefault(p => p.DeviceName == monitor.DeviceName);
            if (old == null) return monitor;

            monitor.IsEnabled       = old.IsEnabled;
            monitor.CustomTheme     = old.CustomTheme;
            monitor.CustomOpacity   = old.CustomOpacity is { } o ? Math.Clamp(o, 0.3, 1) : null;
            monitor.CustomBarHeight = old.CustomBarHeight is { } h ? Math.Clamp(h, 24, 44) : null;
            return monitor;
        }).ToList();
    }
}
