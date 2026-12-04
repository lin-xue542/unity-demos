using System;
using UnityEngine;
using UnityEngine.UI;

//通关面板（游戏场景）：CheckWin 通过后由 GameUIController 延迟弹出（等最后一步动画播完再盖灰幕）。
//"下一关"=直接加载下一关（通关的是最后一关时禁用——将来补上第 8~10 关自动恢复）；"重新选关"=打开选关面板。
//壳结构（场景建好）：根 → Dim + Panel → TitleText("顺利通关") / NextButton / SelectButton
public class WinPanel : PopPanel
{
    //请求进入第 nextIndex 关（GameUIController 订阅后调 LoadLevel）
    public event Action<int> OnNextLevelRequested;
    //请求打开选关面板（GameUIController 订阅后路由）
    public event Action OnLevelSelectRequested;

    private Button nextButton;
    private int nextIndex = -1;//GameUIController 在弹出前 Setup 灌进来

    protected override void Awake()
    {
        base.Awake();
        nextButton = transform.Find("Panel/NextButton").GetComponent<Button>();
        nextButton.onClick.AddListener(GoNext);
        transform.Find("Panel/SelectButton").GetComponent<Button>().onClick.AddListener(GoLevelSelect);
    }

    //每次弹出前由 GameUIController 调用：告诉面板"下一关"是第几关
    public void Setup(int nextLevelIndex)
    {
        nextIndex = nextLevelIndex;
    }

    //每次打开时刷新"下一关"按钮：通关的是最后一关（或关卡表没这么多关）时禁用
    protected override void OnOpened()
    {
        nextButton.interactable = nextIndex >= 0 && nextIndex < Levels.All.Length;
    }

    private void GoNext()
    {
        if (nextIndex < 0 || nextIndex >= Levels.All.Length) return;
        OnNextLevelRequested?.Invoke(nextIndex);
        Close();
    }

    private void GoLevelSelect()
    {
        OnLevelSelectRequested?.Invoke();
        Close();
    }
}
