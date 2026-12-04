using UnityEngine;

//关卡解锁进度（数据持久化）：PlayerPrefs 存"最高已解锁关卡下标"——两个音量键的同款方案。
//规则：最开始只有第 1 关（下标 0）解锁；通关第 i 关 → 解锁第 i+1 关。
//选关面板据此渲染格子（解锁可点、锁定灰色）；将来加第 8~10 关数据后格子自动点亮，代码不用动。
public static class LevelProgress
{
    private const string MaxUnlockedKey = "Progress.MaxUnlockedLevel";
    private const int DefaultMaxUnlocked = 0;//默认只有第 1 关（下标 0）解锁

    //当前最高已解锁的关卡下标
    public static int GetMaxUnlocked() => PlayerPrefs.GetInt(MaxUnlockedKey, DefaultMaxUnlocked);

    //某关是否解锁（下标 0 = 第 1 关）
    public static bool IsUnlocked(int levelIndex) => levelIndex <= GetMaxUnlocked();

    //通关了第 currentLevelIndex 关：解锁它的下一关（只在"推进了进度"时写入，重复通关不刷）
    public static void UnlockNext(int currentLevelIndex)
    {
        int next = currentLevelIndex + 1;
        if (next > GetMaxUnlocked())
        {
            PlayerPrefs.SetInt(MaxUnlockedKey, next);
        }
    }
}
