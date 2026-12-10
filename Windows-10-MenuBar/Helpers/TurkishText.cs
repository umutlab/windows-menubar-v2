using System.Globalization;

namespace Windows_10_MenuBar.Helpers;

/// <summary>İl/ilçe adları: sistem dili ne olursa olsun Türkçe I/İ kuralları.</summary>
public static class TurkishText
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static bool AreSame(string? a, string? b)
        => Turkish.CompareInfo.Compare(a, b, CompareOptions.IgnoreCase) == 0
           || string.Equals(Fold(a), Fold(b), System.StringComparison.OrdinalIgnoreCase);

    // İngilizce sistemde kaydedilen "Izmir" / "Imamoğlu" adları noktasızdır
    private static string? Fold(string? value) => value?.Replace('İ', 'I').Replace('ı', 'i');

    public static string ToTitle(string value) => Turkish.TextInfo.ToTitleCase(value);
}
