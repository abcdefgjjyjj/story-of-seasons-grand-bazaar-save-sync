using System.Globalization;
using System.Resources;

namespace GrandBazaarSync;

internal static class Localization
{
    internal sealed record Language(string Code, string Name)
    {
        public override string ToString() => Name;
    }

    internal static IReadOnlyList<Language> Languages { get; } =
        [new("en", "English"), new("zh-CN", "简体中文"), new("ja-JP", "日本語")];

    private static readonly ResourceManager Strings = new("GrandBazaarSync.Strings", typeof(Localization).Assembly);
    private static readonly string PreferenceFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GrandBazaarSync", "language.txt");
    private static CultureInfo culture = CultureInfo.GetCultureInfo("en");

    internal static Language Current { get; private set; } = Languages[0];

    internal static void Initialize()
    {
        try
        {
            var code = File.ReadAllText(PreferenceFile).Trim();
            if (Languages.FirstOrDefault(language => language.Code == code) is { } saved) SetLanguage(saved);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void SelectLanguage(Language language)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PreferenceFile)!);
        var pending = PreferenceFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(pending, language.Code);
            File.Move(pending, PreferenceFile, overwrite: true);
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
        SetLanguage(language);
    }

    private static void SetLanguage(Language language)
    {
        culture = CultureInfo.GetCultureInfo(language.Code);
        Current = language;
    }

    internal static string T(string key, params object?[] args)
    {
        var value = Strings.GetString(key, culture) ?? throw new MissingManifestResourceException(key);
        return args.Length == 0 ? value : string.Format(culture, value, args);
    }
}
