using System;
using System.IO;

namespace Windows_10_MenuBar.Helpers;

/// <summary>Release derlemesinde de kalan küçük hata günlüğü. Parola veya medya bilgisi yazılmaz.</summary>
public static class Log
{
    private const long MaxBytes = 256 * 1024;

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Windows10MenuBar", "app.log");

    public static void Error(string context, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var info = new FileInfo(FilePath);
            if (info.Exists && info.Length > MaxBytes) info.Delete();
            File.AppendAllText(FilePath,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {context}: {ex.GetType().Name}: {ex.Message}{Environment.NewLine}");
        }
        catch (IOException) { }                  // günlük yazılamıyorsa yapılacak bir şey yok
        catch (UnauthorizedAccessException) { }
    }
}
