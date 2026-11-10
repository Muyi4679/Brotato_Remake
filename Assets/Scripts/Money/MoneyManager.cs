using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 金钱管理器（经济系统核心）：
/// 1. 记录当前金钱（每局初始为 0，游戏重置时归零）；
/// 2. 怪物死亡时在死亡位置随机掉落若干个金钱物体（每个拾取后 +1）；
/// 3. 提供消费校验接口，钱不够时无法购买商品或刷新商店；
/// 4. 同步更新游戏内（InGamePanel）与商店（ShopPanel）中的 CurrentMoneyText。
/// 该组件在场景中挂在 Managers 物体下，单例规则与退出播放防护统一由 MonoBaseManager 提供。
/// </summary>
public class MoneyManager : MonoBaseManager<MoneyManager>
{
    [Header("金钱显示文本")]
    [Tooltip("InGamePanel 中显示当前金钱的文本")]
    public Text inGameMoneyText;
    [Tooltip("ShopPanel 中显示当前金钱的文本")]
    public Text shopMoneyText;

    [Header("掉落设置")]
    [Tooltip("金钱预制体所在的 Resources 路径（不含扩展名）。目录下所有带 MoneyPickup 的预制体都会进入掉落池")]
    public string moneyPrefabPath = "Prefab/Money";
    [Tooltip("多个金钱掉落时围绕死亡位置的散布半径")]
    public float spawnScatterRadius = 0.8f;

    private int currentMoney = 0;//当前金钱，初始为 0
    private List<GameObject> moneyPrefabs = new List<GameObject>();//从 Resources 目录加载的全部金钱预制体（各自带掉落权重）
    private readonly HashSet<MoneyPickup> activeMoney = new HashSet<MoneyPickup>();//场上尚未被拾取的金钱

    public int CurrentMoney => currentMoney;

    private void OnEnable()
    {
        // 游戏重置（含重新开始）时金钱归零并回收场上的掉落物
        EventCenter.GetInstance().AddEventListener("OnGameReset", ResetMoney);
        // 波次结束时自动清除场上所有未拾取的金钱
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
        // 敌人死亡：经济系统自己监听死亡广播决定是否掉钱，EnemyManager 无需知道金钱系统
        EventCenter.GetInstance().AddEventListener<Enemy>("EnemyDie", OnEnemyDieForMoney);
        // 金钱被拾取：拾取物只负责广播，加钱与文本刷新统一在本管理器处理
        EventCenter.GetInstance().AddEventListener<MoneyPickup>("OnMoneyCollected", OnMoneyCollected);
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener("OnGameReset", ResetMoney);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
        EventCenter.GetInstance().RemoveEventListener<Enemy>("EnemyDie", OnEnemyDieForMoney);
        EventCenter.GetInstance().RemoveEventListener<MoneyPickup>("OnMoneyCollected", OnMoneyCollected);
    }

    private void Start()
    {
        // 开局初始金钱为 0，并刷新一次两个面板的显示
        ResetMoney();
    }

    /// <summary>
    /// 敌人死亡事件处理：只有被玩家击杀（dropMoneyOnDeath=true）的敌人才按其 Stats_Enemy 配置掉落金钱。
    /// 撞到玩家死亡、波次结束清场、失败清场均已把该标志置为 false，不会掉钱。
    /// </summary>
    private void OnEnemyDieForMoney(Enemy enemy)
    {
        if (enemy == null || enemy.enemyStats == null || !enemy.dropMoneyOnDeath) return;

        int minDrop = Mathf.Min(enemy.enemyStats.minMoneyDrop, enemy.enemyStats.maxMoneyDrop);
        int maxDrop = Mathf.Max(enemy.enemyStats.minMoneyDrop, enemy.enemyStats.maxMoneyDrop);
        int dropCount = Random.Range(minDrop, maxDrop + 1);//Random.Range 的 int 上限为独占，故 +1
        if (dropCount > 0)
            SpawnMoneyDrops(enemy.transform.position, dropCount);
    }

    /// <summary>
    /// 拾取事件处理：按拾取物配置的价值加钱，并把它移出"场上金钱"集合（回收由拾取物自行回对象池）
    /// </summary>
    private void OnMoneyCollected(MoneyPickup pickup)
    {
        if (pickup == null || pickup.moneyStats == null) return;

        int amount = pickup.moneyStats.moneyValue;
        if (amount <= 0) return;

        activeMoney.Remove(pickup);
        currentMoney += amount;
        RefreshMoneyText();
        EventCenter.GetInstance().EventTrigger<int>("OnMoneyChanged", currentMoney);
    }

    /// <summary>
    /// 增加金钱（武器回收返款、满槽购买退款等系统入口）
    /// </summary>
    public void AddMoney(int amount)
    {
        if (amount <= 0) return;
        currentMoney += amount;
        RefreshMoneyText();
        EventCenter.GetInstance().EventTrigger<int>("OnMoneyChanged", currentMoney);
    }

    /// <summary>
    /// 尝试消费金钱：余额足够则扣费并返回 true，不足则不扣费并返回 false
    /// </summary>
    public bool TrySpendMoney(int price)
    {
        if (price < 0) price = 0;
        if (currentMoney < price)
        {
            Debug.LogWarning($"金钱不足：需要 {price}，当前只有 {currentMoney}");
            return false;
        }

        currentMoney -= price;
        RefreshMoneyText();
        EventCenter.GetInstance().EventTrigger<int>("OnMoneyChanged", currentMoney);
        return true;
    }

    /// <summary>
    /// 重置：金钱归零，回收场上所有未拾取的金钱，并刷新显示
    /// </summary>
    public void ResetMoney()
    {
        currentMoney = 0;
        ReturnAllMoneyToPool();
        RefreshMoneyText();
        EventCenter.GetInstance().EventTrigger<int>("OnMoneyChanged", currentMoney);
    }

    /// <summary>
    /// 从存档恢复金钱数量（不动场上掉落物，仅设置数值并刷新 UI），供 SaveManager 调用
    /// </summary>
    public void RestoreMoney(int amount)
    {
        currentMoney = Mathf.Max(0, amount);
        RefreshMoneyText();
        EventCenter.GetInstance().EventTrigger<int>("OnMoneyChanged", currentMoney);
    }

    /// <summary>
    /// 在指定位置（通常是敌人死亡位置）掉落若干个金钱：
    /// 每一个金钱都从掉落表中按权重随机选择其中一种预制体（同一种钱可以有多个外观预制体，分别配置权重即可）。
    /// 金钱实例全部走对象池复用，不做运行时生成/销毁物体。
    /// </summary>
    private void SpawnMoneyDrops(Vector3 origin, int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject prefab = PickRandomMoneyPrefab();
            if (prefab == null)
            {
                Debug.LogError("MoneyManager：掉落表/金钱预制体目录中没有可用的金钱预制体，请检查掉落配置");
                continue;
            }

            Vector2 offset = Random.insideUnitCircle * spawnScatterRadius;//圆形范围内随机散布
            Vector3 spawnPos = origin + new Vector3(offset.x, offset.y, 0f);

            GetMoneyFromPool(prefab, spawnPos);
        }
    }

    /// <summary>
    /// 随机选一个本次要掉落的金钱预制体：
    /// 从 Resources 目录加载全部金钱预制体，按各预制体 MoneyPickup.dropWeight 加权随机（权重 0 的不会被选中）。
    /// 权重直接配在每个金钱预制体自己身上，新增金钱只需把预制体放进该目录并设置权重，无需在此接线。
    /// </summary>
    private GameObject PickRandomMoneyPrefab()
    {
        EnsureMoneyPrefabsLoaded();
        if (moneyPrefabs.Count == 0) return null;

        int totalWeight = 0;
        foreach (GameObject prefab in moneyPrefabs)
        {
            if (prefab == null) continue;
            MoneyPickup pickup = prefab.GetComponent<MoneyPickup>();
            if (pickup != null)
                totalWeight += Mathf.Max(0, pickup.dropWeight);
        }

        if (totalWeight <= 0) return null;//所有金钱权重都为 0

        int roll = Random.Range(0, totalWeight);
        foreach (GameObject prefab in moneyPrefabs)
        {
            if (prefab == null) continue;
            MoneyPickup pickup = prefab.GetComponent<MoneyPickup>();
            if (pickup == null) continue;
            roll -= Mathf.Max(0, pickup.dropWeight);
            if (roll < 0) return prefab;
        }
        return null;
    }

    /// <summary>
    /// 从对象池取一个金钱实例（与 EnemyManager 的取物写法一致）：
    /// 池中有对应抽屉时直接取用；池中没有时才按预制体实例化一个并纳入池中。
    /// </summary>
    private void GetMoneyFromPool(GameObject prefab, Vector3 spawnPos)
    {
        if (PoolManager.GetInstance().CheckObj(prefab.name))
        {
            // 池中有回收的同款金钱，直接取用
            PoolManager.GetInstance().GetObj(prefab.name, (moneyObj) =>
            {
                moneyObj.transform.position = spawnPos;
                RegisterSpawnedMoney(moneyObj);
            });
        }
        else
        {
            // 池中没有，按预制体实例化（仅首次使用该外观时发生），之后都走复用
            PoolManager.GetInstance().GetObj(prefab, (moneyObj) =>
            {
                // 实例化出的克隆体名字会带 "(Clone)" 后缀，统一改回预制体名，保证入池/取池键值一致
                moneyObj.name = prefab.name;
                moneyObj.transform.position = spawnPos;
                RegisterSpawnedMoney(moneyObj);
            });
        }
    }

    // 掉落出的金钱登记到"场上金钱"集合，供波次结束/重置时统一回收
    private void RegisterSpawnedMoney(GameObject moneyObj)
    {
        MoneyPickup pickup = moneyObj.GetComponent<MoneyPickup>();
        if (pickup != null) activeMoney.Add(pickup);
    }

    /// <summary>
    /// 波次结束：只清除场上未拾取的金钱，不清空玩家已拥有的金钱数
    /// </summary>
    private void OnWaveEnded(Stats_Wave waveData)
    {
        ReturnAllMoneyToPool();
    }

    // 回收场上所有未拾取的金钱到对象池（波次结束、重置游戏时调用）
    private void ReturnAllMoneyToPool()
    {
        if (activeMoney.Count == 0) return;

        List<MoneyPickup> toReturn = new List<MoneyPickup>(activeMoney);
        foreach (MoneyPickup money in toReturn)
        {
            if (money != null)
                PoolManager.GetInstance().PushObj(money.gameObject.name, money.gameObject);
        }
        activeMoney.Clear();
    }

    // 加载 Resources/Prefab/Money 下的全部金钱预制体（只收集挂了 MoneyPickup 的）
    private void EnsureMoneyPrefabsLoaded()
    {
        if (moneyPrefabs.Count > 0) return;

        GameObject[] prefabs = Resources.LoadAll<GameObject>(moneyPrefabPath);
        moneyPrefabs = new List<GameObject>();
        foreach (GameObject prefab in prefabs)
        {
            if (prefab != null && prefab.GetComponent<MoneyPickup>() != null)
                moneyPrefabs.Add(prefab);
        }

        if (moneyPrefabs.Count == 0)
            Debug.LogError($"MoneyManager：在 Resources/{moneyPrefabPath} 下没有找到任何挂有 MoneyPickup 的金钱预制体");
    }

    // 刷新两个面板的金钱文本（文本未接线时尝试按名字兜底查找）
    private void RefreshMoneyText()
    {
        if (inGameMoneyText == null) inGameMoneyText = FindMoneyText("InGamePanel");
        if (shopMoneyText == null) shopMoneyText = FindMoneyText("ShopPanel");

        if (inGameMoneyText != null) inGameMoneyText.text = currentMoney.ToString();
        if (shopMoneyText != null) shopMoneyText.text = currentMoney.ToString();
    }

    // 兜底：在指定面板（即使处于未激活状态）下按名字递归查找 CurrentMoneyText
    private Text FindMoneyText(string panelName)
    {
        GameObject panel = GameObject.Find(panelName);
        if (panel == null) return null;

        Text[] texts = panel.GetComponentsInChildren<Text>(true);
        foreach (Text text in texts)
        {
            if (text.name == "CurrentMoneyText") return text;
        }
        return null;
    }
}
