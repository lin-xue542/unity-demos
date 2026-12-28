using UnityEngine;

public class LevelConfig
{
    public int index;
    public int targetScore;
    public float timeLimit;
    public Vector2Int[] barriers;

    public LevelConfig(int index, int targetScore, float timeLimit, Vector2Int[] barriers)
    {
        this.index = index;
        this.targetScore = targetScore;
        this.timeLimit = timeLimit;
        this.barriers = barriers;
    }
}

public static class GameProgress
{
    private const string SelectedLevelKey = "candy_selected_level";
    private const string UnlockedKey = "candy_unlocked_level";
    private const string BestScorePrefix = "candy_best_score_";
    private const string BestStarsPrefix = "candy_best_stars_";

    private static readonly LevelConfig[] Levels = new LevelConfig[]
    {
        new LevelConfig(0, 800, 60f, new Vector2Int[0]),
        new LevelConfig(1, 1200, 60f, new Vector2Int[] { new Vector2Int(2, 7), new Vector2Int(6, 7) }),
        new LevelConfig(2, 1600, 60f, new Vector2Int[] { new Vector2Int(2, 7), new Vector2Int(4, 7), new Vector2Int(6, 7) }),
        new LevelConfig(3, 1800, 55f, new Vector2Int[] { new Vector2Int(1, 7), new Vector2Int(4, 7), new Vector2Int(7, 7) }),
        new LevelConfig(4, 2200, 60f, new Vector2Int[] { new Vector2Int(1, 7), new Vector2Int(7, 7) }),
        new LevelConfig(5, 2200, 50f, new Vector2Int[] { new Vector2Int(2, 7), new Vector2Int(6, 7) }),
        new LevelConfig(6, 2600, 55f, new Vector2Int[] { new Vector2Int(0, 7), new Vector2Int(3, 7), new Vector2Int(5, 7), new Vector2Int(8, 7) }),
        new LevelConfig(7, 3000, 60f, new Vector2Int[] { new Vector2Int(1, 7), new Vector2Int(4, 7), new Vector2Int(7, 7) })
    };

    public static int LevelCount { get { return Levels.Length; } }

    public static LevelConfig GetLevel(int index)
    {
        if (index < 0 || index >= Levels.Length) return Levels[0];
        return Levels[index];
    }

    public static int SelectedLevelIndex
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt(SelectedLevelKey, 0), 0, Levels.Length - 1); }
        set
        {
            PlayerPrefs.SetInt(SelectedLevelKey, Mathf.Clamp(value, 0, Levels.Length - 1));
            PlayerPrefs.Save();
        }
    }

    public static int UnlockedLevelCount
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt(UnlockedKey, 1), 1, Levels.Length); }
    }

    public static bool IsLevelUnlocked(int index)
    {
        return index >= 0 && index < UnlockedLevelCount;
    }

    public static int GetBestScore(int index)
    {
        return PlayerPrefs.GetInt(BestScorePrefix + index, 0);
    }

    public static int GetBestStars(int index)
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(BestStarsPrefix + index, 0), 0, 3);
    }

    public static int CalculateStars(int levelIndex, int score)
    {
        LevelConfig cfg = GetLevel(levelIndex);
        if (score < cfg.targetScore) return 0;
        if (score >= Mathf.CeilToInt(cfg.targetScore * 1.5f)) return 3;
        if (score >= Mathf.CeilToInt(cfg.targetScore * 1.25f)) return 2;
        return 1;
    }

    public static int CompleteLevel(int levelIndex, int score)
    {
        int stars = CalculateStars(levelIndex, score);
        if (stars < 1) stars = 1;
        if (score > GetBestScore(levelIndex))
        {
            PlayerPrefs.SetInt(BestScorePrefix + levelIndex, score);
        }
        if (stars > GetBestStars(levelIndex))
        {
            PlayerPrefs.SetInt(BestStarsPrefix + levelIndex, stars);
        }
        int unlocked = UnlockedLevelCount;
        if (levelIndex + 1 < Levels.Length && levelIndex + 2 > unlocked)
        {
            unlocked = levelIndex + 2;
        }
        PlayerPrefs.SetInt(UnlockedKey, Mathf.Clamp(unlocked, 1, Levels.Length));
        PlayerPrefs.Save();
        return stars;
    }

    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(UnlockedKey);
        PlayerPrefs.DeleteKey(SelectedLevelKey);
        for (int i = 0; i < Levels.Length; i++)
        {
            PlayerPrefs.DeleteKey(BestScorePrefix + i);
            PlayerPrefs.DeleteKey(BestStarsPrefix + i);
        }
        PlayerPrefs.Save();
    }
}
