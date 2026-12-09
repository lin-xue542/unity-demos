using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UIManager
{
    private static UIManager instance = new UIManager();
    public static UIManager Instance => instance;

    //用于存储显示着的面板
    private Dictionary<string, BasePanel> panelDic  = new Dictionary<string, BasePanel>();

    //用于设置面板的父对象
    private Transform canvasTrans;

    private UIManager()
    {
        //动态创建Canvas，使得Canvas即使在过场景时也与UI管理器绑定
        GameObject canvas = GameObject.Instantiate(Resources.Load<GameObject>("UI/Canvas"));
        canvasTrans = canvas.transform;
        GameObject.DontDestroyOnLoad(canvas);//保证它过场景不移除
    }

    //显示面板
    public T ShowPanel<T>() where T:BasePanel
    {
        string panelName = typeof(T).Name;//需要保证类型和面板预设体名字相同
        if (panelDic.ContainsKey(panelName))//如果已经显示了
            return panelDic[panelName] as T;
        //显示面板部分
        //构造面板
        GameObject panelObj = GameObject.Instantiate(Resources.Load<GameObject>("UI/"+panelName));
        panelObj.transform.SetParent(canvasTrans,false);//认爹
        T panel = panelObj.GetComponent<T>();
        panelDic.Add(panelName, panel);
        panel.showMe();
        return panel;
    }

    /// <summary>
    /// 隐藏面板
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="isFade">删除方式</param>
    public void HidePanel<T>(bool isFade = true)where T:BasePanel
    {
        string panelName = typeof(T).Name;
        if(panelDic.ContainsKey(panelName))
        {
            if (isFade)
            {
            panelDic[panelName].HideMe(() =>
            { 
                GameObject.Destroy(panelDic[panelName].gameObject);
                panelDic.Remove(panelName);
            });
            }
            else
            {
                GameObject.Destroy(panelDic[panelName].gameObject);
                panelDic.Remove(panelName);
            }

        }
    }
    //得到面板
    public T GetPanel<T>()where T:BasePanel
    {
        if (panelDic.ContainsKey(typeof(T).Name))
        {
            return panelDic[typeof(T).Name] as T;
        }
        else return null;
    }
}
