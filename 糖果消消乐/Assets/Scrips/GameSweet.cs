using UnityEngine;

public class GameSweet : MonoBehaviour
{
    private int x;
    private int y;
    [HideInInspector]//隐藏在检视面板上
    public GameManager gameManager;
    private GameManager.SweetsType type;//在GameManger内定义的结构体类型
    private MoveSweet movedComponent;//移动糖果的组件
    private ColorSweet coloredComponent;//着色糖果的组件
    private ClearedSweet clearedComponent;

    public bool CanMove()
    {
        return movedComponent != null;//有组件可移动，无组件不可移
    }
    public bool CanColor()
    {
        return coloredComponent != null;//有组件可着色，无组件不可
    }
    public bool CanClear()
    {
        return clearedComponent != null;
    }

    private void Awake()
    {
        movedComponent = GetComponent<MoveSweet>();//获得组件，拿不到说明没有，就是null
        coloredComponent = GetComponent<ColorSweet>();
        clearedComponent = GetComponent<ClearedSweet>();
    }

    public ColorSweet ColorComponent1 { get => coloredComponent; }
    public int X { get => x; set { if (CanMove()) x = value; } }
    public int Y { get => y; set { if (CanMove()) y = value; } }
    public GameManager.SweetsType Type { get => type; }
    public MoveSweet MovedComponent1 { get => movedComponent; }
    public ClearedSweet ClearedComponent { get => clearedComponent; }

    public void Init(int _x, int _y, GameManager _gameManager, GameManager.SweetsType _type)
    {
        x = _x;
        y = _y;
        gameManager = _gameManager;
        type = _type;
    }

    //添加监听
    private void OnMouseEnter()//鼠标移入物体
    {
        if (gameManager != null) gameManager.EnterSweet(this);
    }

    private void OnMouseDown()//鼠标在物体上按下左键
    {
        if (gameManager != null) gameManager.PressSweet(this);
    }

    private void OnMouseUp()//鼠标在物体上松开左键
    {
        if (gameManager != null) gameManager.ReleaseSweet();
    }
}
