using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 音乐音效管理器（全局唯一，跨场景）
/// 职责：BGM 播放（只循环前 loopSeconds 秒，跨场景无缝延续）+ 音效叠加播放（播完自动销毁）。
/// 事件驱动：构造时订阅游戏事件（移动失败/普通移动/跨空间/归位）——游戏逻辑只报"发生了什么"，怎么响全部由这里决定。
/// 资源约定：音频文件放 Assets/Resources/Music/ 下（换音效=替换同名文件，不用改代码）。
/// 挂载约定：纯 C# 单例（SingletonBase），首次访问自动创建；帧更新由 MonoMgr 统一驱动。
/// </summary>
public class MusicMgr : SingletonBase<MusicMgr>
{
    #region 背景音乐相关参数
    //背景音乐播放组件（过场景不移除）
    private AudioSource bkMusic = null;
    //背景音乐大小
    private float bkMusicValue = 1f;
    //只用 BGM 的前多少秒做循环（和原 BGMPlayer 行为一致）
    private const float bkLoopSeconds = 16f;
    #endregion

    #region 音效相关参数
    //管理正在播放的音效
    private readonly List<AudioSource> soundList = new List<AudioSource>();
    //音效音量大小
    private float soundValue = 1f;
    //音效是否在播放
    private bool soundIsPlay = true;
    //音效对象根（过场景不移除：跨场景时音效组件不被连带销毁）
    private Transform soundRoot;
    #endregion

    public MusicMgr()
    {
        //启动即用持久化的音量（设置面板改过的值跨会话生效）
        bkMusicValue = SettingsStore.GetBGMVolume();
        soundValue = SettingsStore.GetSFXVolume();

        //音效对象根：过场景不移除
        GameObject root = new GameObject("SoundRoot");
        Object.DontDestroyOnLoad(root);
        soundRoot = root.transform;

        //帧更新：BGM 16 秒循环 + 音效播完回收（统一由 MonoMgr 驱动）
        MonoMgr.Instance.AddFixedUpdateListener(Update);

        //订阅游戏事件 → 播放对应音效（GameController 只负责报事件）
        EventCenter.Instance.AddEventListener(E_EventType.E_Move_Failed, () => PlaySound("SFX_Fail"));
        EventCenter.Instance.AddEventListener(E_EventType.E_Normal_Moved, () => PlaySound("SFX_Move"));
        EventCenter.Instance.AddEventListener(E_EventType.E_Cross_Space_Moved, () => PlaySound("SFX_Space"));
        EventCenter.Instance.AddEventListener(E_EventType.E_Box_Correct, () => PlaySound("SFX_Correct"));
    }

    #region 帧更新（BGM 循环 + 音效回收）
    private void Update()
    {
        //BGM 只播前 bkLoopSeconds 秒：播放位置一旦越过就拨回开头（继续播=循环）
        if (bkMusic != null && bkMusic.isPlaying && bkMusic.time >= bkLoopSeconds)
        {
            bkMusic.time = 0f;
        }
        //如果是音效全部暂停，不做回收处理
        if (!soundIsPlay) return;
        //逆向遍历：播放完的音效销毁并移除（循环音效不收）
        for (int i = soundList.Count - 1; i >= 0; --i)
        {
            AudioSource source = soundList[i];
            if (source == null)//场景切换后残留的已销毁引用
            {
                soundList.RemoveAt(i);
                continue;
            }
            if (!source.isPlaying && !source.loop)
            {
                Object.Destroy(source.gameObject);
                soundList.RemoveAt(i);
            }
        }
    }
    #endregion

    #region 背景音乐相关方法
    //播放背景音乐（BGM 物体过场景不移除，保证切换场景时音乐无缝延续）
    public void PlayBKMusic(string name)
    {
        if (bkMusic == null)
        {
            GameObject obj = new GameObject("BKMusic");
            Object.DontDestroyOnLoad(obj);
            bkMusic = obj.AddComponent<AudioSource>();
            bkMusic.playOnAwake = false;
            bkMusic.loop = true;//保险：即使某帧没来得及归零，也只会循环整曲而不是停住
            bkMusic.spatialBlend = 0f;//2D 播放：背景音乐不做空间衰减
        }
        AudioClip clip = Resources.Load<AudioClip>("Music/" + name);
        if (clip == null)
        {
            Debug.LogError("MusicMgr：Resources/Music/" + name + " 加载失败（文件不存在或路径大小写不符）");
            return;
        }
        bkMusic.clip = clip;
        bkMusic.volume = bkMusicValue;
        bkMusic.Play();
    }

    //停止背景音乐
    public void StopBKMusic()
    {
        if (bkMusic == null) return;
        bkMusic.Stop();
    }

    //暂停背景音乐
    public void PauseBKMusic()
    {
        if (bkMusic == null) return;
        bkMusic.Pause();
    }

    //设置背景音乐大小（即使 BGM 还没创建，改值也保留，创建时生效）
    public void ChangeBKMusicValue(float v)
    {
        bkMusicValue = v;
        if (bkMusic == null) return;
        bkMusic.volume = bkMusicValue;
    }
    #endregion

    #region 音效相关方法
    /// <summary>
    /// 播放指定音效（叠加播放，互不打断；播完自动销毁）
    /// </summary>
    /// <param name="name">音效名字（Music/ 下的文件名）</param>
    /// <param name="isLoop">是否循环</param>
    /// <param name="callBack">播放开始后的回调（可拿到 AudioSource 做 3D 配置）</param>
    public void PlaySound(string name, bool isLoop = false, UnityAction<AudioSource> callBack = null)
    {
        AudioClip clip = Resources.Load<AudioClip>("Music/" + name);
        if (clip == null)
        {
            Debug.LogError("MusicMgr：Resources/Music/" + name + " 加载失败（文件不存在或路径大小写不符）");
            return;
        }
        GameObject go = new GameObject("Sound_" + name);
        go.transform.SetParent(soundRoot, false);
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;//2D 播放：操作反馈音不做空间衰减
        source.clip = clip;
        source.loop = isLoop;
        source.volume = soundValue;
        source.Play();
        soundList.Add(source);
        //传递给外部使用
        callBack?.Invoke(source);
    }

    /// <summary>
    /// 停止播放指定音效
    /// </summary>
    public void StopSound(AudioSource source)
    {
        if (source == null || !soundList.Contains(source)) return;
        source.Stop();
        soundList.Remove(source);
        Object.Destroy(source.gameObject);
    }

    /// <summary>
    /// 改变音效大小
    /// </summary>
    public void ChangeSoundValue(float v)
    {
        soundValue = v;
        for (int i = 0; i < soundList.Count; i++)
        {
            if (soundList[i] != null) soundList[i].volume = v;
        }
    }

    /// <summary>
    /// 继续播放或者暂停所有音效
    /// </summary>
    /// <param name="isPlay">是否是继续播放 true为播放 false为暂停</param>
    public void PlayOrPauseSound(bool isPlay)
    {
        soundIsPlay = isPlay;
        for (int i = 0; i < soundList.Count; i++)
        {
            if (soundList[i] == null) continue;
            if (isPlay) soundList[i].Play();
            else soundList[i].Pause();
        }
    }

    /// <summary>
    /// 清空音效相关记录（切场景时用）
    /// </summary>
    public void ClearSound()
    {
        for (int i = 0; i < soundList.Count; i++)
        {
            if (soundList[i] != null) Object.Destroy(soundList[i].gameObject);
        }
        soundList.Clear();
    }
    #endregion
}
