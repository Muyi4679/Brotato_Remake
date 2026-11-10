using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 抽屉数据  池子中的一列容器
/// </summary>
public class PoolData
{
    //抽屉中 对象挂载的父节点
    public GameObject fatherObj;
    //对象的容器
    public List<GameObject> poolList;

    public PoolData(GameObject obj, GameObject fatherPoolObj)
    {
        //给我们的抽屉 创建一个父对象 并且把他作为我们pool(衣柜)对象的子物体
        fatherObj = new GameObject(obj.name);
        fatherObj.transform.parent = fatherPoolObj.transform;
        poolList = new List<GameObject>() { };
        PushObj(obj);
    }

    /// <summary>
    /// 往抽屉里面 压都东西
    /// </summary>
    /// <param name="obj"></param>
    public void PushObj(GameObject obj)
    {
        //失活 让其隐藏
        obj.SetActive(false);
        //存起来
        poolList.Add(obj);
        //设置父对象
        obj.transform.parent = fatherObj.transform;
    }

    /// <summary>
    /// 从抽屉里面 取东西
    /// </summary>
    /// <returns></returns>
    public GameObject GetObj()
    {
        //取末尾一个：List 尾部删除是 O(1)，头部 RemoveAt(0) 在大批量刷怪时会明显变慢
        int last = poolList.Count - 1;
        GameObject obj = poolList[last];
        poolList.RemoveAt(last);
        //激活 让其显示
        obj.SetActive(true);
        //断开了父子关系
        obj.transform.parent = null;

        return obj;
    }
}
public class PoolManager :BaseManager<PoolManager>
{
    //缓存池容器 （衣柜）
    public Dictionary<string, PoolData> poolDic = new Dictionary<string, PoolData>();

    private GameObject fatherPoolObj;

    /// <summary>
    /// 往外拿东西
    /// </summary>
    /// <param name="name">抽屉/物品名</param>
    /// <returns></returns>
    public void GetObj(string name, UnityAction<GameObject> callBack)
    {
        //有抽屉 并且抽屉里有东西
        if (poolDic.ContainsKey(name) && poolDic[name].poolList.Count > 0)
        {
            callBack(poolDic[name].GetObj());
        }
        else
        {
            //通过异步加载资源 创建对象给外部用
            ResManager.GetInstance().LoadAsync<GameObject>(name, (obj) =>
            {
                obj.name = name;
                callBack(obj);
            });

            //obj = GameObject.Instantiate(Resources.Load<GameObject>(name));
            //把对象名字改的和池子名字一样
            //obj.name = name;
        }
    }

    public void GetObj(GameObject obj, UnityAction<GameObject> callBack) 
    {
        if (poolDic.ContainsKey(obj.name) && poolDic[obj.name].poolList.Count > 0)
        {
            callBack(poolDic[obj.name].GetObj());
        }
        else 
        {
            var gameObj = MonoManager.GetInstance().Instantiate(obj);
            callBack(gameObj);
        }
    }

    public void GetObj(GameObject obj, UnityAction<GameObject> callBack, Vector3 location, Quaternion qua)
    {
        if (poolDic.ContainsKey(obj.name) && poolDic[obj.name].poolList.Count > 0)
        {
            callBack(poolDic[obj.name].GetObj());
        }
        else
        {
            var gameObj = MonoManager.GetInstance().Instantiate(obj,location,qua);
            callBack(gameObj);
        }
    }

    /// <summary>
    /// 换暂时不用的东西给我
    /// </summary>
    /// <param name="name">抽屉/物品名</param>
    /// <param name="obj">要入池的物品</param>
    public void PushObj(string name, GameObject obj)
    {
        if (fatherPoolObj == null)
            fatherPoolObj = new GameObject("Pool");

        //里面有抽屉
        if (poolDic.ContainsKey(name))
        {
            poolDic[name].PushObj(obj);
        }
        //里面没有抽屉
        else
        {
            poolDic.Add(name, new PoolData(obj, fatherPoolObj));
        }
    }

    /// <summary>
    /// 检验对象池
    /// </summary>
    /// <param name="name">要检验的抽屉/物品名</param>
    /// <returns>true:库存充足；false:库存不足或者无此抽屉</returns>
    public bool CheckObj(string name) 
    {
        if (fatherPoolObj == null)
            fatherPoolObj = new GameObject("Pool");
        if (poolDic.ContainsKey(name) && poolDic[name].poolList.Count != 0)
            return true;
        else if (poolDic.ContainsKey(name) && poolDic[name].poolList.Count == 0) 
            return false;
        else
            return false;
    }

    /// <summary>
    /// 查询某个抽屉当前的库存数量
    /// </summary>
    public int GetCachedCount(string name)
    {
        return poolDic.ContainsKey(name) ? poolDic[name].poolList.Count : 0;
    }

    /// <summary>
    /// 直接创建一个新实例并压入池中（波次开始前预热用，避免战斗中临时实例化造成卡顿）
    /// </summary>
    public void CreateToPool(GameObject prefab, string key)
    {
        if (prefab == null) return;
        if (string.IsNullOrEmpty(key)) key = prefab.name;
        if (fatherPoolObj == null)
            fatherPoolObj = new GameObject("Pool");

        GameObject go = MonoManager.GetInstance().Instantiate(prefab);
        go.name = key;
        PushObj(key, go);
    }

    /// <summary>
    /// 清空缓存池的方法 
    /// 主要用在 场景切换时
    /// </summary>
    public void Clear()
    {
        poolDic.Clear();
        fatherPoolObj = null;
    }
}
