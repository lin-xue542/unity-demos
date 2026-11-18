using UnityEngine;

public class MoveBox : MonoBehaviour
{
    private Vector3 targetPosition;
    public float moveSpeed = 15f;
    // 标记自己是不是正在滑动中
    public bool IsMoving { get; private set; } = false;

    // 对外公开的方法
    public void MoveTo(Vector3 worldPos)
    {
        targetPosition = worldPos;
        IsMoving = true; //开始移动
    }

    void Update()
    {
        if (!IsMoving) return;
        // 平滑滑向目标位置
        transform.position = Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);
        // 如果到了，就解除移动状态
        if (Vector3.Distance(transform.position, targetPosition) < 0.001f)
        {
            transform.position = targetPosition; // 强制对齐，防止浮点数误差
            IsMoving = false;
        }
    }
}