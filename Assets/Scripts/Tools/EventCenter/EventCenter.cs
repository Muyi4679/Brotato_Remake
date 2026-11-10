using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;


public abstract class EventInfoBase
{

}

#region Action委托(无返回值)
public class EventInfo<T,Y> : EventInfoBase
{
    public UnityAction<T,Y> actions;

    public EventInfo(UnityAction<T, Y> action)
    {
        actions += action;
    }
}

public class EventInfo<T> : EventInfoBase
{
    public UnityAction<T> actions;

    public EventInfo(UnityAction<T> action)
    {
        actions += action;
    }
}

public class EventInfo : EventInfoBase
{
    public UnityAction actions;

    public EventInfo(UnityAction action)
    {
        actions += action;
    }
}
#endregion

#region Func委托(有返回值)
public class EventInfoFunc<Treturn> : EventInfoBase 
{
    public Func<Treturn> funcs;

    public EventInfoFunc(Func<Treturn> func)
    {
        this.funcs += func;
    }
}

public class EventInfoFunc<T, Treturn> : EventInfoBase 
{
    public Func<T,Treturn> funcs;

    public EventInfoFunc(Func<T, Treturn> func)
    {
        this.funcs += func;
    }
}

public class EventInfoFunc<T, Y, Treturn> : EventInfoBase
{
    public Func<T, Y, Treturn> funcs;

    public EventInfoFunc(Func<T, Y, Treturn> func)
    {
        this.funcs += func;
    }
}
#endregion

public class EventCenter : BaseManager<EventCenter>
{
    //key —— 事件的名字（比如：怪物死亡，玩家死亡，通关 等等）
    //value —— 对应的是 监听这个事件 对应的委托函数们
    private Dictionary<string, EventInfoBase> eventDic = new Dictionary<string, EventInfoBase>();

    #region ActionAddEvent
    public void AddEventListener<T, Y>(string name, UnityAction<T,Y> action)
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            (eventDic[name] as EventInfo<T, Y>).actions += action;
        }
        //没有的情况
        else
        {
            eventDic.Add(name, new EventInfo<T, Y>(action));
        }
    }

    /// <summary>
    /// 监听有一个参数的事件
    /// </summary>
    /// <param name="name">事件的名字</param>
    /// <param name="action">准备用来处理事件 的委托函数</param>
    public void AddEventListener<T>(string name, UnityAction<T> action)
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            (eventDic[name] as EventInfo<T>).actions += action;
        }
        //没有的情况
        else
        {
            eventDic.Add(name, new EventInfo<T>(action));
        }
    }

    /// <summary>
    /// 监听不需要参数传递的事件
    /// </summary>
    /// <param name="name"></param>
    /// <param name="action"></param>
    public void AddEventListener(string name, UnityAction action)
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            (eventDic[name] as EventInfo).actions += action;
        }
        //没有的情况
        else
        {
            eventDic.Add(name, new EventInfo(action));
        }
    }
    #endregion

    #region FuncAddEvent
    /// <summary>
    /// 返回值是EventReturnData类，它包裹着真正的返回需求Treturn，和标识码SourceId
    /// </summary>

    public void AddEventListenerFunc<Treturn>(string name,Func<EventReturnData<Treturn>> func) 
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            (eventDic[name] as EventInfoFunc<EventReturnData<Treturn>>).funcs += func;
        }
        //没有的情况
        else
        {
            eventDic.Add(name, new EventInfoFunc<EventReturnData<Treturn>>(func));
        }
    }


    public void AddEventListenerFunc<T,Treturn>(string name, Func<T, EventReturnData<Treturn>> func)
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            (eventDic[name] as EventInfoFunc<T, EventReturnData<Treturn>>).funcs += func;
        }
        //没有的情况
        else
        {
            eventDic.Add(name, new EventInfoFunc<T, EventReturnData<Treturn>>(func));
        }
    }
    #endregion

    #region ActionEventRemove
    public void RemoveEventListener<T, Y>(string name, UnityAction<T,Y> action)
    {
        if (eventDic.ContainsKey(name))
            (eventDic[name] as EventInfo<T, Y>).actions -= action;
    }

    /// <summary>
    /// 移除对应的事件监听
    /// </summary>
    /// <param name="name">事件的名字</param>
    /// <param name="action">对应之前添加的委托函数</param>
    public void RemoveEventListener<T>(string name, UnityAction<T> action)
    {
        if (eventDic.ContainsKey(name))
            (eventDic[name] as EventInfo<T>).actions -= action;
    }

    /// <summary>
    /// 移除不需要参数的事件
    /// </summary>
    /// <param name="name"></param>
    /// <param name="action"></param>
    public void RemoveEventListener(string name, UnityAction action)
    {
        if (eventDic.ContainsKey(name))
            (eventDic[name] as EventInfo).actions -= action;
    }
    #endregion

    #region FuncRemoveEvent
    public void RemoveEventListenerFunc<Treturn>(string name, Func<EventReturnData<Treturn>> func) 
    {
        if (eventDic.ContainsKey(name))
            (eventDic[name] as EventInfoFunc<EventReturnData<Treturn>>).funcs -= func;
    }

    public void RemoveEventListenerFunc<T, Treturn>(string name, Func<T, EventReturnData<Treturn>> func) 
    {
        if (eventDic.ContainsKey(name))
            (eventDic[name] as EventInfoFunc<T,EventReturnData<Treturn>>).funcs -= func;
    }
    #endregion

    #region ActionEventTrigger
    public void EventTrigger<T,Y>(string name, T info,Y info2)
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            //eventDic[name]();
            if ((eventDic[name] as EventInfo<T, Y>).actions != null)
                (eventDic[name] as EventInfo<T, Y>).actions.Invoke(info,info2);
            //eventDic[name].Invoke(info);
        }
    }

    /// <summary>
    /// 事件触发
    /// </summary>
    /// <param name="name">哪一个名字的事件触发了</param>
    public void EventTrigger<T>(string name, T info)
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            //eventDic[name]();
            if ((eventDic[name] as EventInfo<T>).actions != null)
                (eventDic[name] as EventInfo<T>).actions.Invoke(info);
            //eventDic[name].Invoke(info);
        }
    }

    /// <summary>
    /// 事件触发（不需要参数的）
    /// </summary>
    /// <param name="name"></param>
    public void EventTrigger(string name)
    {
        //有没有对应的事件监听
        //有的情况
        if (eventDic.ContainsKey(name))
        {
            //eventDic[name]();
            if ((eventDic[name] as EventInfo).actions != null)
                (eventDic[name] as EventInfo).actions.Invoke();
            //eventDic[name].Invoke(info);
        }
    }
    #endregion

    #region FuncEventTrigger
    public List<EventReturnData<Treturn>> EventTriggerFunc<T, Treturn>(string name, T info)
{
    var results = new List<EventReturnData<Treturn>>();
    
    // 检查事件是否存在
    if (!eventDic.TryGetValue(name, out var eventObj))
        return results;
    
    // 类型转换并验证
    var eventInfo = eventObj as EventInfoFunc<T, EventReturnData<Treturn>>;
    if (eventInfo == null)
        return results;
    
    // 获取委托链并检查是否有订阅者,Invocation是Invoke的n.
    var invocationList = eventInfo.funcs?.GetInvocationList();
    if (invocationList == null || invocationList.Length == 0)
        return results;
    
    // 遍历调用所有订阅者，带异常处理
    foreach (var handler in invocationList)
    {
        try
        {
            // 转换为具体委托类型以提高效率
            if (handler is Func<T, EventReturnData<Treturn>> func)
            {
                results.Add(func(info));
            }
            else
            {
                // 兼容无法转换的情况
                var returnData = handler.DynamicInvoke(info);
                results.Add(returnData as EventReturnData<Treturn>);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"事件[{name}]的订阅者调用失败: {e.Message}");
        }
    }
    
    return results;
}


    public List<EventReturnData<Treturn>> EventTriggerFunc<Treturn>(string name) 
    {
        var results = new List<EventReturnData<Treturn>>();
        // 检查事件是否存在
        if (!eventDic.TryGetValue(name, out var eventObj))
            return results;

        // 类型转换并验证
        var eventInfo = eventObj as EventInfoFunc<EventReturnData<Treturn>>;
        if (eventInfo == null)
            return results;

        // 获取委托链并检查是否有订阅者,Invocation是Invoke的n.
        var invocationList = eventInfo.funcs?.GetInvocationList();
        if (invocationList == null || invocationList.Length == 0)
            return results;

        // 遍历调用所有订阅者，带异常处理
        foreach (var handler in invocationList)
        {
            try
            {
                // 转换为具体委托类型以提高效率
                if (handler is Func<EventReturnData<Treturn>> func)
                {
                    results.Add(func());
                }
                else
                {
                    // 兼容无法转换的情况
                    var returnData = handler.DynamicInvoke();
                    results.Add(returnData as EventReturnData<Treturn>);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"事件[{name}]的订阅者调用失败: {e.Message}");
            }
        }

        return results;
    }
    #endregion

    /// <summary>
    /// 清空事件中心
    /// 主要用在 场景切换时
    /// </summary>
    public void Clear()
    {
        eventDic.Clear();
    }
}

// 定义返回值数据结构（包含订阅者标识和实际值）
public class EventReturnData<T>
{
    // 订阅者唯一标识（如系统名称、类名等）
    public string SourceId { get; set; }
    // 实际返回值
    public T Value { get; set; }

    public EventReturnData(string sourceId, T value)
    {
        SourceId = sourceId;
        Value = value;
    }
}

