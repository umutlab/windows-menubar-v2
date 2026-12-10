using System;

namespace Windows_10_MenuBar.Helpers;

public static class TrustedUrl
{
    /// <summary>Sunucudan gelen bir adresi takip etmeden önce: yalnızca HTTPS ve beklenen alan adı.</summary>
    public static bool IsHttpsOnHost(string? url, string host)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
           && uri.Scheme == Uri.UriSchemeHttps
           && (uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase)
               || uri.Host.EndsWith("." + host, StringComparison.OrdinalIgnoreCase));
}
