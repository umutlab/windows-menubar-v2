using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Windows_10_MenuBar.Helpers;
using Windows_10_MenuBar.Models;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace Windows_10_MenuBar.Services;

public class WeatherResult
{
    public bool Failed { get; init; }
    public string Condition { get; init; } = string.Empty;
    public string Tooltip   { get; init; } = string.Empty;
    public SymbolRegular Icon { get; init; } = SymbolRegular.WeatherSunny24;
}

public class WeatherService
{
    private static readonly HttpClient _http = new()
        { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1024 * 1024 };

    private List<CityData> _cities = new();
    private string _province = string.Empty;
    private string _district = string.Empty;

    // ── City data ────────────────────────────────────────────────────────────

    public IReadOnlyList<CityData> Cities => _cities;

    public void LoadCities()
    {
        try
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "cities.json");
            if (!File.Exists(path)) return;
            var json = File.ReadAllText(path);
            _cities = JsonSerializer.Deserialize<List<CityData>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch (Exception ex) { Log.Error("cities.json", ex); }
    }

    public IEnumerable<string> GetDistrictsFor(string province)
    {
        var city = _cities.FirstOrDefault(c => TurkishText.AreSame(c.name, province));
        return city?.counties?
            .Select(TurkishText.ToTitle)
            ?? Enumerable.Empty<string>();
    }

    // ── Location settings ────────────────────────────────────────────────────

    public void SetLocation(string province, string district)
    {
        _province = province;
        _district = district;
    }

    // ── Weather fetch ────────────────────────────────────────────────────────

    public async Task<WeatherResult> FetchAsync()
    {
        try
        {
            double lat, lon;
            string city;

            if (string.IsNullOrWhiteSpace(_province))
            {
                (lat, lon, city) = await GetLocationFromIpAsync();
            }
            else
            {
                var nominatim = await TryGetLocationFromNominatimAsync();
                if (nominatim.HasValue)
                {
                    (lat, lon, city) = nominatim.Value;
                }
                else
                {
                    var local = TryGetLocationFromCitiesJson();
                    if (local.HasValue) (lat, lon, city) = local.Value;
                    else return new WeatherResult { Condition = "Bulunamadı", Tooltip = $"{_province} bulunamadı." };
                }
            }

            return await FetchOpenMeteoAsync(lat, lon, city);
        }
        catch (Exception ex)
        {
            Log.Error("hava durumu", ex);
            return new WeatherResult { Failed = true, Condition = "Hata", Tooltip = "Hava durumu alınamadı." };
        }
    }

    public async Task RunLoopAsync(Func<WeatherResult, Task> onUpdate, CancellationToken ct = default)
    {
        while (!ct.IsCancellationRequested)
        {
            bool failed = false;
            try
            {
                var result = await FetchAsync();
                failed = result.Failed;
                await onUpdate(result);
            }
            catch (OperationCanceledException) { break; }
            catch { }

            // Açılışta ağ hazır değilse 30 dakika "Hata" göstermesin
            try { await Task.Delay(TimeSpan.FromMinutes(failed ? 1 : 30), ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    // ── Private helpers ──────────────────────────────────────────────────────

    private static async Task<(double lat, double lon, string city)> GetLocationFromIpAsync()
    {
        // HTTPS: konum bilgisi ağda açık metin gitmesin / değiştirilemesin
        var json = await _http.GetStringAsync("https://ipwho.is/?fields=success,latitude,longitude,city");
        var data = JsonSerializer.Deserialize<JsonElement>(json);
        if (!data.GetProperty("success").GetBoolean())
            throw new HttpRequestException("IP konumu alınamadı.");
        double lat = data.GetProperty("latitude").GetDouble();
        double lon = data.GetProperty("longitude").GetDouble();
        string city = data.TryGetProperty("city", out var cp) ? cp.GetString() ?? "Şehir" : "Şehir";
        return (lat, lon, city);
    }

    private async Task<(double lat, double lon, string city)?> TryGetLocationFromNominatimAsync()
    {
        try
        {
            string query = string.IsNullOrWhiteSpace(_district)
                ? $"{_province}, Turkey"
                : $"{_district}, {_province}, Turkey";

            using var req = new HttpRequestMessage(HttpMethod.Get,
                $"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(query)}&format=json&limit=1");
            req.Headers.Add("User-Agent", "Windows10MenuBarApp/1.0");

            var resp = await _http.SendAsync(req);
            var json = await resp.Content.ReadAsStringAsync();
            var results = JsonSerializer.Deserialize<JsonElement>(json);

            if (results.ValueKind != JsonValueKind.Array || results.GetArrayLength() == 0) return null;

            var first = results[0];
            if (!first.TryGetProperty("lat", out var lp) || !first.TryGetProperty("lon", out var np)) return null;

            double lat = double.Parse(lp.GetString() ?? "0", CultureInfo.InvariantCulture);
            double lon = double.Parse(np.GetString() ?? "0", CultureInfo.InvariantCulture);
            string city = string.IsNullOrWhiteSpace(_district) ? _province : _district;
            return (lat, lon, city);
        }
        catch (Exception ex) { Log.Error("ilçe konumu", ex); return null; }
    }

    private (double lat, double lon, string city)? TryGetLocationFromCitiesJson()
    {
        var known = _cities.FirstOrDefault(c => TurkishText.AreSame(c.name, _province));
        if (known == null || string.IsNullOrEmpty(known.latitude)) return null;

        double lat = double.Parse(known.latitude, CultureInfo.InvariantCulture);
        double lon = double.Parse(known.longitude, CultureInfo.InvariantCulture);
        string city = _province; // koordinat ilin; ilçe adıyla gösterme
        return (lat, lon, city);
    }

    private static async Task<WeatherResult> FetchOpenMeteoAsync(double lat, double lon, string city)
    {
        string url = $"https://api.open-meteo.com/v1/forecast" +
                     $"?latitude={lat.ToString(CultureInfo.InvariantCulture)}" +
                     $"&longitude={lon.ToString(CultureInfo.InvariantCulture)}" +
                     $"&current_weather=true";

        var json = await _http.GetStringAsync(url);
        var data = JsonSerializer.Deserialize<JsonElement>(json);

        if (!data.TryGetProperty("current_weather", out var cw))
            return new WeatherResult { Condition = "?", Tooltip = city };

        double temp = cw.GetProperty("temperature").GetDouble();
        int code    = cw.GetProperty("weathercode").GetInt32();

        return new WeatherResult
        {
            Condition = $"{Math.Round(temp)}°C",
            Tooltip   = $"{city} - Hava Durumu",
            Icon      = CodeToIcon(code),
        };
    }

    public static SymbolRegular CodeToIcon(int code) => code switch
    {
        0          => SymbolRegular.WeatherSunny24,
        1 or 2     => SymbolRegular.WeatherPartlyCloudyDay24,
        3          => SymbolRegular.WeatherCloudy24,
        >= 45 and <= 48 => SymbolRegular.WeatherFog24,
        >= 51 and <= 67 => SymbolRegular.WeatherRainShowersDay24,
        >= 71 and <= 82 => SymbolRegular.WeatherSnowflake24,
        >= 95      => SymbolRegular.WeatherThunderstorm24,
        _          => SymbolRegular.WeatherSunny24,
    };
}
