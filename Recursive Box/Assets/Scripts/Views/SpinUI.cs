using UnityEngine;

//UI 匀速自转（挂哪转哪）：绕 Z 轴持续旋转的通用小装饰组件。
//主界面的设置齿轮用它缓缓转动；以后其他 UI 装饰想要同款动效直接挂。
//帧更新统一交给 MonoMgr：Awake 注册、OnDestroy 注销。
public class SpinUI : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 12f;//每秒转多少度（正=顺时针，"缓缓"约 12°/s=30 秒一圈）

    private void Awake()
    {
        MonoMgr.Instance.AddUpdateListener(UpdateDrive);
    }

    private void OnDestroy()
    {
        //场景关闭时 MonoMgr 可能已先被销毁：判空后再注销，避免关闭过程中触发单例重建
        MonoMgr mono = MonoMgr.Instance;
        if (mono != null) mono.RemoveUpdateListener(UpdateDrive);
    }

    private void UpdateDrive()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
    }
}
