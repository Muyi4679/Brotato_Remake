using UnityEngine;

/// <summary>
/// MonoBehaviour 场景单例基类：项目中所有管理器统一继承本类，避免每个管理器重复编写单例样板代码。
/// 约定：管理器默认挂在场景 Managers 物体下（依赖 Inspector 序列化引用），
/// Instance 找不到实例时只在场景中查找、仍找不到则返回 null（由调用方判空），不自动创建空壳物体。
/// 没有场景依赖、允许懒创建的管理器（如选择界面管理器、计时器管理器）使用 GetOrCreateInstance()。
/// 内置退出播放防护：应用退出/停止播放期间不再查找或创建物体，
/// 避免在其他物体的 OnDisable/OnDestroy 中访问单例时于场景关闭途中新建物体。
/// </summary>
/// <typeparam name="T">管理器类型，使用 curiously recurring 模式：class XxxManager : MonoBaseManager&lt;XxxManager&gt;</typeparam>
public abstract class MonoBaseManager<T> : MonoBehaviour where T : MonoBaseManager<T>
{
    private static T instance;
    private static bool isQuitting = false;//是否正在退出应用/停止播放：退出期间禁止查找与创建物体

    /// <summary>
    /// 单例入口：返回场景中已有的实例；没有则在场景中查找一次；退出播放期间或确实不存在时返回 null
    /// </summary>
    public static T Instance
    {
        get
        {
            if (isQuitting) return null;

            if (instance == null)
                instance = FindObjectOfType<T>();

            return instance;
        }
    }

    /// <summary>
    /// 懒创建入口：供不依赖场景序列化数据的管理器使用。
    /// 场景中没有实例时自动创建一个物体（优先挂到 Managers 物体下）并挂载组件
    /// </summary>
    public static T GetOrCreateInstance()
    {
        if (isQuitting) return null;

        if (Instance != null) return instance;

        GameObject managerObj = new GameObject(typeof(T).Name);
        GameObject managersObj = GameObject.Find("Managers");
        if (managersObj != null)
            managerObj.transform.SetParent(managersObj.transform);
        instance = managerObj.AddComponent<T>();
        return instance;
    }

    /// <summary>
    /// 统一单例初始化：重复实例直接销毁整个物体，唯一实例注册后调用 OnInit 完成子类初始化。
    /// 子类不要再写 Awake，初始化逻辑放到 OnInit 中（重复实例被销毁时不会执行 OnInit）
    /// </summary>
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        isQuitting = false;//重新播放时清除上一局残留的退出标志（未重载域的情况）
        instance = this as T;
        OnInit();
    }

    /// <summary>
    /// 子类初始化入口（替代各自的 Awake），仅在成为唯一单例时执行一次
    /// </summary>
    protected virtual void OnInit() { }

    protected virtual void OnApplicationQuit()
    {
        // 应用退出/编辑器停止播放时最先回调，标记后单例不再查找或创建物体
        isQuitting = true;
    }

    protected virtual void OnDestroy()
    {
        // 只有当前正式实例被销毁才释放引用并标记退出；重复实例被销毁时不能误伤
        if (instance == this)
        {
            instance = null;
            isQuitting = true;
        }
    }
}
