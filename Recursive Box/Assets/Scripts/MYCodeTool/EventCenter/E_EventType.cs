/// <summary>
/// 事件类型 枚举
/// 约定：在事件中心触发/订阅时使用；需要传参的用泛型版本，多参数用数据结构类封装。
/// </summary>
public enum E_EventType
{
    /// <summary>
    /// 怪物死亡事件 —— 参数：Monster
    /// </summary>
    E_Monster_Dead,
    /// <summary>
    /// 玩家获取奖励 —— 参数：int
    /// </summary>
    E_Player_GetReward,
    /// <summary>
    /// 测试用事件 —— 参数：无
    /// </summary>
    E_Test,
    /// <summary>
    /// 场景正在加载的事件（用于更新加载进度条）—— 参数：float
    /// </summary>
    E_SceneLoadChange,
    /// <summary>
    /// 热建输入事件 —— 参数：float
    /// </summary>
    E_Input_Vertical,
    E_Input_Horizontal,

    //==== 游戏逻辑事件（GameController 发布，MusicMgr/UI 等订阅）====
    /// <summary>
    /// 失效移动（撞墙/推不动）—— 参数：无
    /// </summary>
    E_Move_Failed,
    /// <summary>
    /// 普通移动成功（含推箱，本步没有实体跨空间）—— 参数：无
    /// </summary>
    E_Normal_Moved,
    /// <summary>
    /// 本步有实体跨越空间（玩家进出容器/箱子推入推出/递归传送）—— 参数：无
    /// </summary>
    E_Cross_Space_Moved,
    /// <summary>
    /// 类型配对归位（玩家压U/箱子压N）—— 参数：无
    /// </summary>
    E_Box_Correct,
    /// <summary>
    /// 通关 —— 参数：int（刚通关的关卡下标，0 起）
    /// </summary>
    E_Level_Completed,

    //==== 输入事件（InputMgr 检测到按键后发布）====
    E_Input_Up,
    E_Input_Down,
    E_Input_Left,
    E_Input_Right,
    /// <summary>
    /// 回溯（Z 键）
    /// </summary>
    E_Input_Undo,
    /// <summary>
    /// 重开本关（R 键）
    /// </summary>
    E_Input_Restart,
    /// <summary>
    /// 鼠标左键（视角进入容器）
    /// </summary>
    E_Input_LeftClick,
    /// <summary>
    /// 鼠标右键（视角退出一层）
    /// </summary>
    E_Input_RightClick,
}
