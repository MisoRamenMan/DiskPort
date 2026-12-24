using System.Globalization;
using System.IO;

namespace RetroFDFormat;

public enum UiLanguage { Ja, En, Es, Pt, Ko }

/// <summary>言語の選択リストに出す1行。名前はその言語自身の書き方にする。</summary>
public sealed record LanguageItem(UiLanguage Language, string Name, string Font)
{
    public override string ToString() => Name;   // 読み上げソフト用
}

/// <summary>表示言語。選んだ言語は次回起動時も使う。</summary>
public static class Loc
{
    static readonly string SettingPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiskPort", "language.txt");

    public static readonly LanguageItem[] Languages =
    [
        new(UiLanguage.Ja, "日本語", "Yu Gothic UI"),
        new(UiLanguage.En, "English", "Segoe UI"),
        new(UiLanguage.Es, "Español", "Segoe UI"),
        new(UiLanguage.Pt, "Português (Brasil)", "Segoe UI"),
        new(UiLanguage.Ko, "한국어", "Malgun Gothic"),
    ];

    public static UiLanguage Current { get; set; } = LoadInitial();

    /// <summary>今の表示言語の文言を返す。</summary>
    public static string T(string ja, string en, string es, string pt, string ko) => Current switch
    {
        UiLanguage.Ja => ja,
        UiLanguage.Es => es,
        UiLanguage.Pt => pt,
        UiLanguage.Ko => ko,
        _ => en,
    };

    /// <summary>前回の選択があればそれ、なければ Windows の表示言語で決める。どれでもなければ英語。</summary>
    static UiLanguage LoadInitial()
    {
        try
        {
            if (FromCode(File.ReadAllText(SettingPath).Trim()) is { } saved) return saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return FromCode(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? UiLanguage.En;
    }

    static UiLanguage? FromCode(string code) => code switch
    {
        "ja" => UiLanguage.Ja,
        "en" => UiLanguage.En,
        "es" => UiLanguage.Es,
        "pt" => UiLanguage.Pt,
        "ko" => UiLanguage.Ko,
        _ => null,
    };

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingPath)!);
            File.WriteAllText(SettingPath, Current.ToString().ToLowerInvariant());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* 覚えられないだけなので続ける */ }
    }
}
