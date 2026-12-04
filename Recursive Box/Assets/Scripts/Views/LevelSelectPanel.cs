using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

//选关面板（游戏场景）：一排关卡格子，点击解锁的关卡直接重新加载（GameUIController 订阅回调调 LoadLevel）。
//格子运行时代码生成（不进场景文件）：关卡数量变化只改常量/加数据，场景不用重摆。
//壳结构（场景建好）：根 → Dim + Panel → TitleText + Grid(GridLayoutGroup 自动排 5×2)
//格子状态（每次打开时刷新）：解锁=白格黑字可点；锁定=灰格暗字不可点（含还没写数据的第 8~10 关）
public class LevelSelectPanel : PopPanel
{
    private const int CellCount = 10;//预留十个关卡位（当前关卡表没写满也先占位）

    //选中了第 levelIndex 关（0 起，GameUIController 订阅后调 GameController.LoadLevel）
    public event Action<int> OnLevelChosen;

    private Button[] cells = new Button[CellCount];
    private BoxSpriteCache box;//格子用的白色方块图（懒得每次 AssetDatabase）

    //简单缓存：格子生成在运行时，直接 Resources.Load 拿白方块图
    private class BoxSpriteCache
    {
        public Sprite Sprite;
        public BoxSpriteCache() { Sprite = Resources.Load<Sprite>("Prefabs/../Arts/EasyShape/Box") ?? Resources.Load<Sprite>("Arts/EasyShape/Box"); }
    }

    protected override void Awake()
    {
        base.Awake();
        var grid = transform.Find("Panel/Grid");
        for (int i = 0; i < CellCount; i++)
        {
            cells[i] = CreateCell(grid, i);
        }
    }

    //每次打开都按最新解锁进度刷新格子
    protected override void OnOpened()
    {
        for (int i = 0; i < CellCount; i++)
        {
            //可点条件：解锁 且 关卡表里真有这关的数据（第 8~10 关等数据补上后自动点亮）
            bool unlocked = LevelProgress.IsUnlocked(i) && i < Levels.All.Length;
            cells[i].interactable = unlocked;
            cells[i].image.color = unlocked ? Color.white : new Color(0.28f, 0.32f, 0.40f, 0.95f);//锁定=暗蓝灰
            cells[i].GetComponentInChildren<TextMeshProUGUI>().color = unlocked ? Color.black : new Color(0.55f, 0.58f, 0.65f);
        }
    }

    //生成一个关卡格子：白色圆角方块 + 居中数字（第 i+1 关）
    private Button CreateCell(Transform grid, int index)
    {
        var go = new GameObject("Cell" + (index + 1), typeof(RectTransform), typeof(Image), typeof(Button));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(grid, false);
        var img = go.GetComponent<Image>();
        img.sprite = box == null ? (box = new BoxSpriteCache()).Sprite : box.Sprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;//方块风格不要按钮变色
        int captured = index;//闭包捕获
        btn.onClick.AddListener(() => TryChoose(captured));

        var textGo = new GameObject("Text", typeof(RectTransform));
        var trt = textGo.GetComponent<RectTransform>();
        trt.SetParent(go.transform, false);
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        var tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = (index + 1).ToString();
        tmp.fontSize = 34;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.black;
        tmp.raycastTarget = false;
        return btn;
    }

    //只有解锁（且有数据）的格子会走到这（interactable=false 的按钮不派发点击）
    private void TryChoose(int levelIndex)
    {
        if (levelIndex >= Levels.All.Length) return;
        OnLevelChosen?.Invoke(levelIndex);
        Close();
    }
}
