using MegaCrit.Sts2.Core.Localization;

namespace Ronova;

/// <summary>
/// Provides localized character labels; card, power, and other model text is loaded from
/// the game's normal localization tables bundled under pack/Ronova/localization.
/// </summary>
public static class RonovaLocalization
{
    public static string Language
    {
        get
        {
            try { return LocManager.Instance?.Language ?? "zhs"; }
            catch { return "zhs"; }
        }
    }

    public static string CharacterName => Language switch
    {
        "eng" or "deu" or "fra" or "esp" or "spa" => "Ronova",
        "rus" => "Ронова",
        "jpn" => "ロノヴァ",
        "kor" => "로나바",
        "zhs" or "zht" => "若娜瓦",
        _ => "Ronova"
    };
}
