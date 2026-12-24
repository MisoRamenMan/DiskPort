using System.Globalization;
using System.IO;

namespace RetroFDFormat;

public enum UiLanguage { Ja, En, Es }

/// <summary>表示言語(日本語 / 英語 / スペイン語)。選んだ言語は次回起動時も使う。</summary>
public static class Loc
{
    static readonly string SettingPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiskPort", "language.txt");

    public static UiLanguage Current { get; set; } = LoadInitial();

    /// <summary>今の表示言語の文言を返す。</summary>
    public static string T(string ja, string en, string es) => Current switch { UiLanguage.Ja => ja, UiLanguage.Es => es, _ => en };

    /// <summary>前回の選択があればそれ、なければ Windows の表示言語で決める。</summary>
    static UiLanguage LoadInitial()
    {
        try
        {
            switch (File.ReadAllText(SettingPath).Trim())
            {
                case "ja": return UiLanguage.Ja;
                case "en": return UiLanguage.En;
                case "es": return UiLanguage.Es;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch { "ja" => UiLanguage.Ja, "es" => UiLanguage.Es, _ => UiLanguage.En };
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingPath)!);
            File.WriteAllText(SettingPath, Current switch { UiLanguage.Ja => "ja", UiLanguage.Es => "es", _ => "en" });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* 覚えられないだけなので続ける */ }
    }
}
