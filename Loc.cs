using System.Globalization;
using System.IO;

namespace RetroFDFormat;

/// <summary>表示言語(日本語 / 英語)。選んだ言語は次回起動時も使う。</summary>
public static class Loc
{
    static readonly string SettingPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiskPort", "language.txt");

    public static bool IsJapanese { get; set; } = LoadInitial();

    /// <summary>今の表示言語の文言を返す。</summary>
    public static string T(string ja, string en) => IsJapanese ? ja : en;

    /// <summary>前回の選択があればそれ、なければ Windows の表示言語で決める。</summary>
    static bool LoadInitial()
    {
        try
        {
            switch (File.ReadAllText(SettingPath).Trim())
            {
                case "ja": return true;
                case "en": return false;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja";
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingPath)!);
            File.WriteAllText(SettingPath, IsJapanese ? "ja" : "en");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* 覚えられないだけなので続ける */ }
    }
}
