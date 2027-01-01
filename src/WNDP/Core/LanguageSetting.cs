using System.Globalization;

namespace Wndp;

/// <summary>Remembers the interface language; follows the Windows display language until one is chosen.</summary>
internal static class LanguageSetting
{
    private static readonly string FilePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WNDP", "language.txt");

    public static string Load()
    {
        try
        {
            var saved = File.Exists(FilePath) ? File.ReadAllText(FilePath).Trim() : "";
            if (saved is "tr" or "en") return saved;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
    }

    public static void Save(string language)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, language);
    }
}
