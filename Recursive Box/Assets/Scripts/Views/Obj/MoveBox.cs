using UnityEngine;

/// <summary>
/// 逐格匀速滑动组件：挂在场景树里一切"会动的东西"上——每个 Space 根（容器/递归箱被推时整棵子树跟着滑）、
/// 每只箱子实体、每个迷你玩家。普通同图移动用默认 0.15 秒；跨空间步/传送步由上层传 0.5 秒统一时长
/// （否则同图的玩家 0.15 秒走完，会追上还在半路的幽灵箱/传送替身造成穿模）。
/// 本组件只认局部坐标（跟着所在空间根缩放）；世界坐标系的动画（玩家实体/幽灵箱/替身）不挂它。
/// </summary>
public class MoveBox : MonoBehaviour
{
    private Vector3 startPosition;//本次滑动的起点（局部坐标）
    private Vector3 targetPosition;//本次滑动的终点（局部坐标）
    private float moveTimer;//已经滑了多久
    public float moveDuration = 0.15f;//每次移动的默认用时（秒）：不管嵌套层级怎么缩放，移动节奏都一致
    private float activeDuration;//本次移动实际用的时长（MoveTo 指定或默认 moveDuration）
    // 标记自己是不是正在滑动中
    public bool IsMoving { get; private set; } = false;

    // 对外公开的方法（局部坐标）；duration>0 时用指定时长（跨空间步统一 0.5 秒防穿模），0 用默认时长
    public void MoveTo(Vector3 localPos, float duration = 0f)
    {
        //移动途中又收到新目标：从当前位置重新计时，保证衔接平滑
        startPosition = transform.localPosition;
        targetPosition = localPos;
        moveTimer = 0f;
        activeDuration = duration > 0f ? duration : moveDuration;
        IsMoving = true;
    }

    void Update()
    {
        if (!IsMoving) return;
        moveTimer += Time.deltaTime;
        float k = Mathf.Clamp01(moveTimer / Mathf.Max(activeDuration, 0.0001f));
        // 在固定时长内从起点匀速滑到终点
        transform.localPosition = Vector3.Lerp(startPosition, targetPosition, k);
        // 时间到：精确落格，解除移动状态
        if (k >= 1f)
        {
            transform.localPosition = targetPosition;
            IsMoving = false;
        }
    }
}
