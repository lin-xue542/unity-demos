using UnityEngine;

//背景音乐播放器（跨场景全局唯一）：DontDestroyOnLoad 单例——主界面与游戏场景共用同一段 BGM，
//切场景无缝延续不重头播。谁需要音乐谁调 EnsureInstance()（主界面 MenuController、游戏场景 AudioManager 都会调）。
//音乐文件 Assets/Resources/Used/BGM.wav（运行时 Resources.Load，换曲=替换同名文件，不用改代码）。
//职责边界：音效归每场景自己的 AudioManager；BGM 全游戏只有这一份。
public class BGMPlayer : MonoBehaviour
{
    public static BGMPlayer Instance { get; private set; }

    [Range(0f, 1f)] public float volume = 1f;//音量（Inspector 拖动实时生效）

    [Header("背景音乐")]
    [SerializeField] private float loopSeconds = 16f;//只用 BGM 的前多少秒做循环

    private AudioSource source;

    //确保全局有且只有一个 BGMPlayer：已存在=什么都不做（跨场景延续），不存在=创建一个不随场景销毁的实例
    public static void EnsureInstance()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("BGMPlayer");
        go.AddComponent<BGMPlayer>();
        DontDestroyOnLoad(go);
    }

    private void Awake()
    {
        //单例防御：EnsureInstance 已保证唯一，这里兜底处理将来手工往场景里拖重复实例的情况
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        volume = SettingsStore.GetBGMVolume();//启动即用持久化的音量（设置面板改过的值跨会话生效）
        source = gameObject.AddComponent<AudioSource>();
        source.clip = Resources.Load<AudioClip>("Used/BGM");
        source.loop = true;//保险：即使某帧没来得及归零，也只会循环整曲而不是停住
        source.playOnAwake = false;
        source.spatialBlend = 0f;//2D 播放：背景音乐不做空间衰减
        if (source.clip == null) Debug.LogError("BGMPlayer：Resources/Used/BGM 加载失败（文件不存在或路径大小写不符）");
        else source.Play();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (source == null) return;
        source.volume = volume;
        //只播前 loopSeconds 秒：播放位置一旦越过就拨回开头（继续播=循环）
        if (source.isPlaying && source.time >= loopSeconds)
        {
            source.time = 0f;
        }
    }
}
