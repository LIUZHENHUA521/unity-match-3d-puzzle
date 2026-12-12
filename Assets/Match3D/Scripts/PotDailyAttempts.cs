using UnityEngine;

// The legacy device total cannot be attributed to individual tiers.
public static class PotDailyAttempts {
    static string Key(string owner, string tier) => "pot.result.attempts." + owner + "." + tier;

    public static int Read(string owner, string tier, string date) {
        string key = Key(owner, tier);
        return PlayerPrefs.GetString(key + ".date") == date ? PlayerPrefs.GetInt(key) : 0;
    }

    public static void Record(string owner, string tier, string date) {
        string key = Key(owner, tier);
        PlayerPrefs.SetInt(key, Read(owner, tier, date) + 1);
        PlayerPrefs.SetString(key + ".date", date);
    }
}
