using UnityEngine;

public static class GameSettings
{
    private const string MusicKey = "candy_music_enabled";
    private const string SfxKey = "candy_sfx_enabled";

    public static bool MusicEnabled
    {
        get { return PlayerPrefs.GetInt(MusicKey, 1) == 1; }
        set
        {
            PlayerPrefs.SetInt(MusicKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool SfxEnabled
    {
        get { return PlayerPrefs.GetInt(SfxKey, 1) == 1; }
        set
        {
            PlayerPrefs.SetInt(SfxKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
