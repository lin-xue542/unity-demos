using UnityEngine;
using UnityEngine.UI;

//游戏场景的 UI 控制器：路由——退出按钮弹确认面板、"重新选关"开选关面板、选关后 LoadLevel、
//通关后弹胜利面板（延迟半秒，等最后一步的动画走完再盖灰幕）、胜利面板进下一关、返回主菜单换场景。
//还提供一个静态闸门 IsAnyPanelOpen：GameController.Update 用它在面板打开时冻住游戏输入。
//挂载约定：SampleScene 的 GameCanvas（Canvas 下唯一，全场景只有一份 UI 入口）。
public class GameUIController : MonoBehaviour
{
    //面板是否开着（静态查询：GameController 的输入闸门要用，避免它反向找 Controller）
    public static bool IsAnyPanelOpen
    {
        get
        {
            var panels = instance != null ? instance.GetComponentsInChildren<PopPanel>(true) : null;
            if (panels == null) return false;
            foreach (var p in panels) if (p != null && p.IsOpen) return true;
            return false;
        }
    }
    private static GameUIController instance;

    private ExitConfirmPanel exitConfirm;
    private LevelSelectPanel levelSelect;
    private WinPanel winPanel;
    private GameController game;

    private void Start()
    {
        //从主菜单进来的开场：先弹选关面板（灰幕盖住底下已加载好的第 1 关，选了再玩）
        UIMgr.Instance.ShowPanel<LevelSelectPanel>();
    }

    private void Awake()
    {
        instance = this;
        exitConfirm = transform.Find("ExitConfirmPanel").GetComponent<ExitConfirmPanel>();
        levelSelect = transform.Find("LevelSelectPanel").GetComponent<LevelSelectPanel>();
        winPanel = transform.Find("WinPanel").GetComponent<WinPanel>();
        game = FindFirstObjectByType<GameController>();

        //退出按钮（Canvas 直属，右上角）
        var exitGo = transform.Find("ExitButton");
        if (exitGo != null)
        {
            var exitBtn = exitGo.GetComponent<Button>();
            exitBtn.transition = Selectable.Transition.None;
            exitBtn.onClick.AddListener(OpenExitConfirm);
        }
        else Debug.LogWarning("GameUIController：没找到 ExitButton，退出点击不工作");

        //面板路由（显示统一走 UIMgr 管理）
        exitConfirm.OnLevelSelectRequested += OpenLevelSelect;//确认面板要选关 → 开选关面板
        levelSelect.OnLevelChosen += OnLevelChosen;//选关面板选了关 → LoadLevel
        winPanel.OnNextLevelRequested += OnLevelChosen;//胜利面板进下一关 → 同样 LoadLevel
        winPanel.OnLevelSelectRequested += OpenLevelSelect;//胜利面板要选关 → 开选关面板

        //选关面板"返回主菜单"按钮（壳结构固定路径，直接挂回调）
        var menuBtn = transform.Find("LevelSelectPanel/Panel/MainMenuButton");
        if (menuBtn != null) menuBtn.GetComponent<Button>().onClick.AddListener(ReturnToMainMenu);
        else Debug.LogWarning("GameUIController：没找到 MainMenuButton，返回主菜单不工作");

        //通关事件：延迟半秒弹"顺利通关"（灰幕一盖动画全看不见了，等最后一步走完）
        EventCenter.Instance.AddEventListener<int>(E_EventType.E_Level_Completed, OnLevelCompleted);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (exitConfirm != null) exitConfirm.OnLevelSelectRequested -= OpenLevelSelect;
        if (levelSelect != null) levelSelect.OnLevelChosen -= OnLevelChosen;
        if (winPanel != null)
        {
            winPanel.OnNextLevelRequested -= OnLevelChosen;
            winPanel.OnLevelSelectRequested -= OpenLevelSelect;
        }
        EventCenter.Instance.RemoveEventListener<int>(E_EventType.E_Level_Completed, OnLevelCompleted);
    }

    //打开退出确认面板 / 选关面板（UIMgr 统一管理显示；用方法组保证 OnDestroy 能退订）
    private void OpenExitConfirm()
    {
        UIMgr.Instance.ShowPanel<ExitConfirmPanel>();
    }

    private void OpenLevelSelect()
    {
        UIMgr.Instance.ShowPanel<LevelSelectPanel>();
    }

    //通关回调（levelIndex=刚通关的关）：延迟 0.5 秒弹胜利面板，并告诉它"下一关"是第几关
    private void OnLevelCompleted(int levelIndex)
    {
        winPanel.Setup(levelIndex + 1);
        //延迟弹窗交给计时器统一管理（不受 Time.timeScale 影响，0.5 秒=500 毫秒）
        TimerMgr.Instance.CreateTimer(true, 500, OpenWinPanel);
    }

    private void OpenWinPanel()
    {
        UIMgr.Instance.ShowPanel<WinPanel>();
    }

    //选关回调（面板只报"选了哪关"，真正重载游戏由这里执行）
    private void OnLevelChosen(int levelIndex)
    {
        if (game == null) game = FindFirstObjectByType<GameController>();
        if (game != null) game.LoadLevel(levelIndex);
    }

    //返回主菜单（选关面板"返回主菜单"按钮的回调）：MusicMgr 是全局单例，音乐无缝带回主菜单
    public void ReturnToMainMenu()
    {
        SceneMgr.Instance.LoadScene("MainScene");
    }
}
