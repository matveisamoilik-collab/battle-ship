using UnityEngine;

// Which map pages the player has unlocked. Map 1 = levels 1–7 (always), map 2 = levels 8+ (unlocked by winning Level 7).
public static class MapProgress
{
    public const string Map2Key = "Map2Unlocked";
    public const int    PageCount = 2;

    public static bool Map2Unlocked
    {
        get
        {
            // Players who already beat Level 7 before this flag existed (Kraken win counted) get map 2 straight away.
            if (!PlayerPrefs.HasKey(Map2Key)
                && (KrakenUnlock.Wins > 0 || KrakenUnlock.Owned || PlayerPrefs.GetInt("CurrentLevel", 1) >= 8))
                Unlock();
            return PlayerPrefs.GetInt(Map2Key, 0) == 1;
        }
    }

    public static int UnlockedPages => Map2Unlocked ? 2 : 1;

    public static void Unlock()
    {
        PlayerPrefs.SetInt(Map2Key, 1);
        PlayerPrefs.Save();
    }

    // "resetl" promo code: back to level 1 also locks map 2 again.
    public static void Lock()
    {
        PlayerPrefs.SetInt(Map2Key, 0);
        PlayerPrefs.Save();
    }
}
