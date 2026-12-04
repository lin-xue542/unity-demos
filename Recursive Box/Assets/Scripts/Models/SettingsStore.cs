using UnityEngine;

//游戏设置存取（数据持久化）：PlayerPrefs——两个音量 float 而已，不值得引入文件/ScriptableObject 的复杂度；
//PlayerPrefs 编辑器与打包行为一致、跨会话自动保留，是这个量级设置项的标准方案。
//写入策略：滑条每动一格就即时保存（量级极小，无性能顾虑，用户中途退出也不丢）。
public static class SettingsStore
{
    private const string BGMVolumeKey = "Settings.BGMVolume";
    private const string SFXVolumeKey = "Settings.SFXVolume";
    private const float DefaultVolume = 1f;

    public static float GetBGMVolume() => PlayerPrefs.GetFloat(BGMVolumeKey, DefaultVolume);
    public static void SetBGMVolume(float value) => PlayerPrefs.SetFloat(BGMVolumeKey, Mathf.Clamp01(value));

    public static float GetSFXVolume() => PlayerPrefs.GetFloat(SFXVolumeKey, DefaultVolume);
    public static void SetSFXVolume(float value) => PlayerPrefs.SetFloat(SFXVolumeKey, Mathf.Clamp01(value));
}
