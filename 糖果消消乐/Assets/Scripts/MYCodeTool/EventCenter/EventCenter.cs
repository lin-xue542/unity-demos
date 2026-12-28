using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 事件中心模块 
/// </summary>
public class EventCenter: SingletonBase<EventCenter>
{
    /*使用方式：在E_EventType枚举中添加枚举作为事件名，使用公共方法来"触发/订阅/退订"
     * 注册的事件如果需要参数，需要指明类型。
     * 触发方法：EventTrigger   订阅方法：AddEventListener  退订方法：RemoveEventListener  
     * 清空订阅：Clear    清空指定事件订阅：ClearEvent
     * 需要传参就使用泛型类版本，多个参数则需要用数据结构类封装
     */

    #region 需要使用的内部类
    /// <summary>
    /// 利用里氏替换原则：让字典可以装填子类
    /// </summary>
    private abstract class EventInfoBase { }

    /// <summary>
    /// 用于存储泛型委托
    /// </summary>
    /// <typeparam name="T">事件要传的参数</typeparam>
    private class EventInfo<T> : EventInfoBase
    {
        //传多参数的解决方案：用数据结构类进行封装
        public UnityAction<T> actions;

        public EventInfo(UnityAction<T> action)
        {
            actions += action;
        }
    }

    /// <summary>
    /// 用于存储无参委托
    /// </summary>
    private class EventInfo : EventInfoBase
    {
        public UnityAction actions;

        public EventInfo(UnityAction action)
        {
            actions += action;
        }
    }
    #endregion

    //用于记录对应事件 关联的 对应的逻辑
    private Dictionary<E_EventType, EventInfoBase> eventDic = new Dictionary<E_EventType, EventInfoBase>();

    /// <summary>
    /// 触发事件 
    /// </summary>
    /// <param name="eventName">事件名</param>
    public void EventTrigger<T>(E_EventType eventName, T info)
    {
        //有人订阅,就执行委托
        if(eventDic.ContainsKey(eventName))
        {
            (eventDic[eventName] as EventInfo<T>).actions?.Invoke(info);
        }
    }

    /// <summary>
    /// 触发事件(无参)
    /// </summary>
    /// <param name="eventName"></param>
    public void EventTrigger(E_EventType eventName)
    {
        //有人订阅,就执行委托
        if (eventDic.ContainsKey(eventName))
        {
            (eventDic[eventName] as EventInfo).actions?.Invoke();
        }
    }


    /// <summary>
    /// 添加事件监听
    /// </summary>
    /// <param name="eventName">事件名</param>
    /// <param name="func">委托</param>
    public void AddEventListener<T>(E_EventType eventName, UnityAction<T> func)
    {
        //如果已经存在关心事件的委托记录 直接添加即可
        if (eventDic.ContainsKey(eventName))
        {
            (eventDic[eventName] as EventInfo<T>).actions += func;
        }
        else
        {
            eventDic.Add(eventName, new EventInfo<T>(func));
        }
    }
    /// <summary>
    /// 添加事件监听(无参)
    /// </summary>
    /// <param name="eventName">事件名</param>
    /// <param name="func">委托</param>
    public void AddEventListener(E_EventType eventName, UnityAction func)
    {
        //如果已经存在关心事件的委托记录 直接添加即可
        if (eventDic.ContainsKey(eventName))
        {
            (eventDic[eventName] as EventInfo).actions += func;
        }
        else
        {
            eventDic.Add(eventName, new EventInfo(func));
        }
    }

    /// <summary>
    /// 移除事件监听
    /// </summary>
    /// <param name="eventName">事件名</param>
    /// <param name="func">委托</param>
    public void RemoveEventListener<T>(E_EventType eventName, UnityAction<T> func)
    {
        if (eventDic.ContainsKey(eventName))
            (eventDic[eventName] as EventInfo<T>).actions -= func;
    }

    /// <summary>
    /// 移除事件监听(无参)
    /// </summary>
    /// <param name="eventName">事件名</param>
    /// <param name="func">委托</param>
    public void RemoveEventListener(E_EventType eventName, UnityAction func)
    {
        if (eventDic.ContainsKey(eventName))
            (eventDic[eventName] as EventInfo).actions -= func;
    }

    /// <summary>
    /// 清空所有事件监听
    /// </summary>
    public void Clear()
    {
        eventDic.Clear();
    }

    /// <summary>
    /// 清除指定事件的所有监听
    /// </summary>
    /// <param name="eventName">事件名</param>
    public void ClearEvent(E_EventType eventName)
    {
        //字典的内置方法，查不到时不会报错
        eventDic.Remove(eventName);
    }
}
