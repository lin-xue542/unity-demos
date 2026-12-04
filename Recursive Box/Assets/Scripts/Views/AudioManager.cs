using System;
using UnityEngine;

//音效播放管理（纯订阅方，不含任何游戏规则）：
//订阅 GameController 的四个移动事件 → 播放对应音效。
//背景音乐不在这管——全局唯一的 BGMPlayer 负责跨场景的同一段音乐（Awake 里只确保它存在）。
//音频文件在 Assets/Resources/Used/ 下（运行时 Resources.Load 加载，换音效=替换同名文件即可，不用改代码）。
//挂载约定：与 GameController 同一个物体（Awake 里 GetComponent 订阅；Awake 全部先于 Start，订阅一定赶在第一次输入之前完成）。
public class AudioManager : MonoBehaviour
{
    [Header("音量（Inspector 拖动实时生效）")]
    [Range(0f, 1f)] public float sfxVolume = 1f;//音效音量（BGM 音量在 BGMPlayer 上）

    private AudioSource sfxSource;//音效源：PlayOneShot 支持多条叠加（跨空间音与归位音可能同时响）

    private void Awake()
    {
        //背景音乐：主界面已在播就无缝延续；直接 Play 本场景（开发调试）也会补一份
        BGMPlayer.EnsureInstance();

        //订阅控制器的事件：控制器只管"发生了什么"，怎么响全部由这里决定
        GameController ctrl = GetComponent<GameController>();
        ctrl.OnMoveFailed += PlayFail;
        ctrl.OnNormalMoved += PlayMove;
        ctrl.OnCrossSpaceMoved += PlaySpace;
        ctrl.OnBoxCorrect += PlayCorrect;

        sfxVolume = SettingsStore.GetSFXVolume();//启动即用持久化的音量（设置面板改过的值跨会话生效）
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;//2D 播放：UI/操作反馈音不做空间衰减
    }

    private void OnDestroy()
    {
        //规范退订：组件销毁时把订阅还回去（防止悬空订阅指向已销毁的播放器）
        GameController ctrl = GetComponent<GameController>();
        if (ctrl == null) return;
        ctrl.OnMoveFailed -= PlayFail;
        ctrl.OnNormalMoved -= PlayMove;
        ctrl.OnCrossSpaceMoved -= PlaySpace;
        ctrl.OnBoxCorrect -= PlayCorrect;
    }

    private void Update()
    {
        //音量实时跟随 Inspector（PlayOneShot 播放中的那几条用的是播出时刻的值，下一声就生效）
        sfxSource.volume = sfxVolume;
    }

    //四个事件各自对应的音效
    private void PlayFail() { PlayOneShot("SFX_Fail"); }
    private void PlayMove() { PlayOneShot("SFX_Move"); }
    private void PlaySpace() { PlayOneShot("SFX_Space"); }
    private void PlayCorrect() { PlayOneShot("SFX_Correct"); }

    //播放一个音效（叠加播放，互不打断）
    private void PlayOneShot(string clipName)
    {
        AudioClip clip = LoadClip(clipName);
        if (clip == null) return;
        sfxSource.PlayOneShot(clip);
    }

    //从 Resources/Used/ 加载音频（路径区分大小写，文件名与文件夹名保持一致）
    private static AudioClip LoadClip(string clipName)
    {
        AudioClip clip = Resources.Load<AudioClip>("Used/" + clipName);
        if (clip == null) Debug.LogError("AudioManager：Resources/Used/" + clipName + " 加载失败（文件不存在或路径大小写不符）");
        return clip;
    }
}
