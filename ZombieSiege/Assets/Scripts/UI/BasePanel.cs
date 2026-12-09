using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public abstract class BasePanel : MonoBehaviour
{
    private CanvasGroup canvasGroup;
    private float alphaSpeed = 10;
    public bool isShow = false;     //显示/隐藏
    private UnityAction hideCallBack = null;

    protected virtual void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)    //如果忘加了
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }
    protected virtual void Start()
    {
        Init();
    }
    protected virtual void Update()
    {
        if(isShow&&canvasGroup.alpha != 1)
        {
            canvasGroup.alpha += alphaSpeed * Time.deltaTime;
            if (canvasGroup.alpha >= 1) canvasGroup.alpha = 1;
        }else if(!isShow&&canvasGroup.alpha!=0)
        {
            canvasGroup.alpha -= alphaSpeed * Time.deltaTime;
            if (canvasGroup.alpha <= 0)
            {
                canvasGroup.alpha = 0;
                hideCallBack?.Invoke();
            }
        }
    }

    /// <summary>
    /// 注册控件事件的方法 所有子面板都需要注册控件事件
    /// </summary>
    public abstract void Init();

    /// <summary>
    /// 显示自己
    /// </summary>
    public virtual void showMe()
    {
        canvasGroup.alpha = 0;
        isShow = true;
    }

    /// <summary>
    /// 隐藏自己
    /// </summary>
    public virtual void HideMe(UnityAction canllBack)
    {
        hideCallBack = canllBack;
        canvasGroup.alpha = 1;
        isShow = false;
    }
}
