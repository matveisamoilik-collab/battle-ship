using UnityEngine;

// Kraken ship unlock: win Level 7 (Kraken's Throne) WinsNeeded times. Wins are counted from the version
// that added the ship (earlier Level 7 wins were never saved). Stored in PlayerPrefs.
public static class KrakenUnlock
{
    public const string OwnedKey   = "KrakenShipOwned";
    public const string WinsKey    = "KrakenWins";
    public const string ShipId     = "kraken";   // "SelectedShip" value
    public const int    WinsNeeded = 3;

    public static bool Owned => PlayerPrefs.GetInt(OwnedKey, 0) == 1;
    public static int  Wins  => PlayerPrefs.GetInt(WinsKey, 0);

    // Counts one Level 7 win. Returns the (translated) unlock line for the victory panel on the win that unlocks
    // the ship, otherwise null — the win progress itself is kept secret (never shown to the player).
    public static string RegisterWin()
    {
        if (Owned) return null;
        int wins = Mathf.Min(Wins + 1, WinsNeeded);
        PlayerPrefs.SetInt(WinsKey, wins);
        if (wins >= WinsNeeded) PlayerPrefs.SetInt(OwnedKey, 1);
        PlayerPrefs.Save();
        return wins >= WinsNeeded ? Loc.T("NEW SHIP: KRAKEN!") : null;
    }

    // "resett" promo code: removes the ship and the win progress. Returns false when there was nothing to reset.
    public static bool Reset()
    {
        if (!Owned && Wins == 0) return false;
        PlayerPrefs.DeleteKey(OwnedKey);
        PlayerPrefs.DeleteKey(WinsKey);
        if (PlayerPrefs.GetString("SelectedShip", "blue") == ShipId)
            PlayerPrefs.SetString("SelectedShip", "blue");
        return true;
    }
}
