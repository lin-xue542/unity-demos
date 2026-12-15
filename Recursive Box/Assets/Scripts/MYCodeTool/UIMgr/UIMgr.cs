using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// 层级枚举
/// </summary>
public enum E_UILayer
{
    /// <summary>
    /// 最底层
    /// </summary>
    Bottom,
    /// <summary>
    /// 中层
    /// </summary>
    Middle,
    /// <summary>
    /// 高层
    /// </summary>
    Top,
    /// <summary>
    /// 系统层 最高层
    /// </summary>
    System,
}

/// <summary>
/// 管理所有UI面板的管理器（全局唯一）
/// 使用方式：ShowPanel&lt;T&gt;() 显示 / HidePanel&lt;T&gt;() 隐藏（T 继承 BasePanel）。
/// 本项目约定：面板直接搭在场景的 Canvas 里（不预制体化）——ShowPanel 优先接管场景里已有的面板实例，
/// 找不到时才走预制体异步加载（Resources/ui/面板名，保留框架原有能力）。
/// 注意：预制体加载路径下面板预设体名要和面板类名一致！！！！！
/// </summary>
public class UIMgr : SingletonBase<UIMgr>
{
    /// <summary>
    /// 主要用于里式替换原则 在字典中 用父类容器装载子类对象
    /// </summary>
    private abstract class BasePanelInfo
    {
        /// <summary>
        /// 登记的面板实例是否已被销毁（跨场景单例的"僵尸引用"：切场景会销毁面板，但字典里还留着引用）
        /// </summary>
        public abstract bool IsDestroyed { get; }
    }

    /// <summary>
    /// 用于存储面板信息 和加载完成的回调函数的
    /// </summary>
    /// <typeparam name="T">面板的类型</typeparam>
    private class PanelInfo<T> : BasePanelInfo where T : BasePanel
    {
        public T panel;
        public UnityAction<T> callBack;
        public bool isHide;

        //ReferenceEquals 为 false 说明不是"还没加载"；再和 null 比较为 true = Unity 对象已销毁
        public override bool IsDestroyed
        {
            get { return !ReferenceEquals(panel, null) && panel == null; }
        }

        public PanelInfo(UnityAction<T> callBack)
        {
            this.callBack += callBack;
        }
    }

    private Camera uiCamera;
    private Canvas uiCanvas;
    private EventSystem uiEventSystem;

    //层级父对象
    private Transform bottomLayer;
    private Transform middleLayer;
    private Transform topLayer;
    private Transform systemLayer;

    /// <summary>
    /// 用于存储所有的面板对象
    /// </summary>
    private Dictionary<string, BasePanelInfo> panelDic = new Dictionary<string, BasePanelInfo>();

    /// <summary>
    /// 获取对应层级的父对象
    /// </summary>
    public Transform GetLayerFather(E_UILayer layer)
    {
        switch (layer)
        {
            case E_UILayer.Bottom:
                return bottomLayer;
            case E_UILayer.Middle:
                return middleLayer;
            case E_UILayer.Top:
                return topLayer;
            case E_UILayer.System:
                return systemLayer;
            default:
                return null;
        }
    }

    /// <summary>
    /// 剔除已被销毁的面板登记：UIMgr 是跨场景单例，切场景会销毁面板实例，
    /// 但字典里还留着旧场景的僵尸引用（C# 引用非空、Unity 对象已销毁）
    /// </summary>
    private void PruneDestroyedPanel(string panelName)
    {
        BasePanelInfo info;
        if (panelDic.TryGetValue(panelName, out info) && info.IsDestroyed)
            panelDic.Remove(panelName);
    }

    /// <summary>
    /// 显示面板：优先接管场景里已有的面板实例；找不到才走预制体加载
    /// </summary>
    /// <typeparam name="T">面板的类型</typeparam>
    /// <param name="layer">面板显示的层级（仅预制体加载时生效）</param>
    /// <param name="callBack">加载完成后的回调（场景面板会同步回调）</param>
    /// <param name="isSync">是否采用同步加载 默认为false</param>
    public void ShowPanel<T>(E_UILayer layer = E_UILayer.Middle, UnityAction<T> callBack = null, bool isSync = false) where T : BasePanel
    {
        //获取面板名（预制体名必须和面板类名一致）
        string panelName = typeof(T).Name;
        //先剔除场景卸载留下的僵尸登记：否则会被误判成"异步加载中"，面板再也显示不出来
        PruneDestroyedPanel(panelName);
        //已登记过
        if (panelDic.ContainsKey(panelName))
        {
            PanelInfo<T> panelInfo = panelDic[panelName] as PanelInfo<T>;
            //正在异步加载中：记下回调，加载完再调
            if (panelInfo.panel == null)
            {
                panelInfo.isHide = false;
                if (callBack != null) panelInfo.callBack += callBack;
            }
            else//已经加载结束：激活 + 执行默认显示逻辑
            {
                if (!panelInfo.panel.gameObject.activeSelf)
                    panelInfo.panel.gameObject.SetActive(true);
                panelInfo.panel.ShowMe();
                callBack?.Invoke(panelInfo.panel);
            }
            return;
        }

        //没登记过：先找场景里已有的面板实例（项目面板都搭在场景 Canvas 里）
        T scenePanel = Object.FindObjectOfType<T>(true);
        if (scenePanel != null)
        {
            PanelInfo<T> info = new PanelInfo<T>(null);
            info.panel = scenePanel;
            panelDic.Add(panelName, info);
            if (!scenePanel.gameObject.activeSelf) scenePanel.gameObject.SetActive(true);
            scenePanel.ShowMe();
            callBack?.Invoke(scenePanel);
            return;
        }

        //场景里没有：走预制体异步加载（保持框架原有能力）
        panelDic.Add(panelName, new PanelInfo<T>(callBack));
        EnsureUIEnvironment();
        ABResMgr.Instance.LoadResAsync<GameObject>("ui", panelName, (res) =>
        {
            PanelInfo<T> panelInfo = panelDic[panelName] as PanelInfo<T>;
            //异步加载结束前就想要隐藏该面板了
            if (panelInfo.isHide)
            {
                panelDic.Remove(panelName);
                return;
            }
            //层级的处理（避免没有按指定规则传递层级参数）
            Transform father = GetLayerFather(layer);
            if (father == null) father = middleLayer;
            //创建到对应父对象下 并且保持原本的缩放大小
            GameObject panelObj = GameObject.Instantiate(res, father, false);
            T panel = panelObj.GetComponent<T>();
            panel.ShowMe();
            panelInfo.callBack?.Invoke(panel);
            //回调执行完 将其清空 避免内存泄漏
            panelInfo.callBack = null;
            //存储panel
            panelInfo.panel = panel;
        }, isSync);
    }

    /// <summary>
    /// 隐藏面板
    /// </summary>
    /// <typeparam name="T">面板类型</typeparam>
    public void HidePanel<T>(bool isDestory = false) where T : BasePanel
    {
        string panelName = typeof(T).Name;
        PruneDestroyedPanel(panelName);
        if (!panelDic.ContainsKey(panelName)) return;
        PanelInfo<T> panelInfo = panelDic[panelName] as PanelInfo<T>;
        //正在加载中
        if (panelInfo.panel == null)
        {
            panelInfo.isHide = true;
            panelInfo.callBack = null;
        }
        else//已经加载结束
        {
            panelInfo.panel.HideMe();
            if (isDestory)
            {
                GameObject.Destroy(panelInfo.panel.gameObject);
                panelDic.Remove(panelName);
            }
            else
                panelInfo.panel.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 获取面板（面板开着才回调）
    /// </summary>
    public void GetPanel<T>(UnityAction<T> callBack) where T : BasePanel
    {
        string panelName = typeof(T).Name;
        PruneDestroyedPanel(panelName);
        if (!panelDic.ContainsKey(panelName)) return;
        PanelInfo<T> panelInfo = panelDic[panelName] as PanelInfo<T>;
        //正在加载中：等加载结束再回调
        if (panelInfo.panel == null) panelInfo.callBack += callBack;
        //加载结束 并且没有隐藏
        else if (!panelInfo.isHide) callBack?.Invoke(panelInfo.panel);
    }

    /// <summary>
    /// 为控件添加自定义事件（保证控件上只会挂载一个 EventTrigger）
    /// </summary>
    public static void AddCustomEventListener(UIBehaviour control, EventTriggerType type, UnityAction<BaseEventData> callBack)
    {
        EventTrigger trigger = control.GetComponent<EventTrigger>();
        if (trigger == null) trigger = control.gameObject.AddComponent<EventTrigger>();
        EventTrigger.Entry entry = new EventTrigger.Entry();
        entry.eventID = type;
        entry.callback.AddListener(callBack);
        trigger.triggers.Add(entry);
    }

    /// <summary>
    /// 预制体加载路径的 UI 环境（相机/Canvas/层级容器/EventSystem）：项目面板都在场景里，正常永远走不到这里
    /// </summary>
    private void EnsureUIEnvironment()
    {
        if (uiCanvas != null) return;
        //动态创建唯一的Canvas和EventSystem（摄像机）
        uiCamera = GameObject.Instantiate(ResMgr.Instance.Load<GameObject>("UI/UICamera")).GetComponent<Camera>();
        //ui摄像机过场景不移除 专门用来渲染UI面板
        GameObject.DontDestroyOnLoad(uiCamera.gameObject);
        //动态创建Canvas
        uiCanvas = GameObject.Instantiate(ResMgr.Instance.Load<GameObject>("UI/Canvas")).GetComponent<Canvas>();
        //设置使用的UI摄像机
        uiCanvas.worldCamera = uiCamera;
        //过场景不移除
        GameObject.DontDestroyOnLoad(uiCanvas.gameObject);
        //找到层级父对象
        bottomLayer = uiCanvas.transform.Find("Bottom");
        middleLayer = uiCanvas.transform.Find("Middle");
        topLayer = uiCanvas.transform.Find("Top");
        systemLayer = uiCanvas.transform.Find("System");
        //动态创建EventSystem
        uiEventSystem = GameObject.Instantiate(ResMgr.Instance.Load<GameObject>("UI/EventSystem")).GetComponent<EventSystem>();
        GameObject.DontDestroyOnLoad(uiEventSystem.gameObject);
    }
}
