using UnityEngine;

//UI 匀速自转（挂哪转哪）：绕 Z 轴持续旋转的通用小装饰组件。
//主界面的设置齿轮用它缓缓转动；以后其他 UI 装饰想要同款动效直接挂。
public class SpinUI : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 12f;//每秒转多少度（正=顺时针，"缓缓"约 12°/s=30 秒一圈）

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
    }
}
