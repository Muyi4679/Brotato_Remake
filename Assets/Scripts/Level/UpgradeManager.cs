using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 升级管理器（复刻原版 Brotato 波次结束选增益流程）：
/// 1. 战斗中每升一级：立即 +1 最大生命，并把一次升级选择记入待处理队列；
/// 2. 波次结束后、商店打开前：由 MyUIManager 调用 RollNewOffers() 抽 4 张升级卡；
/// 3. 玩家每次选卡立即应用加成，选完后广播 OffersFinishedEvent，由 MyUIManager 打开商店；
/// 4. 抽卡规则（简化原版）：1 级必白、5 级必蓝、10/15/20 级必紫，其余等级按等级线性掷稀有度；
/// 5. 监听 OnGameReset/OnStartGame 清空待处理数量。
/// </summary>
public class UpgradeManager : MonoBaseManager<UpgradeManager>
{
    public const string UpgradeDataPath = "ScriptableObject/Character/Player/UpgradeStats/Upgrades";
    public const string OffersFinishedEvent = "OnUpgradeOffersFinished";

    /// <summary>
    /// 一次升级卡抽取结果：词条 + 档位（0白/1蓝/2紫/3红）
    /// </summary>
    public class Offer
    {
        public Stats_Upgrade stat;
        public int tier;
    }

    readonly List<Stats_Upgrade> pool = new List<Stats_Upgrade>();//全部词条池
    readonly List<Offer> currentOffers = new List<Offer>();//当前面板上的 4 张卡

    int pendingUpgradeCount;//本波累计还未消耗的升级次数
    int rerollCount;//本次升级阶段内已刷新的次数（每次波次结束清零）
    bool suppressLevelChanged;//读档期间屏蔽等级变化结算

    public int PendingUpgradeCount => pendingUpgradeCount;
    public bool HasPendingUpgrades => pendingUpgradeCount > 0;
    public IReadOnlyList<Offer> CurrentOffers => currentOffers;

    /// <summary>
    /// 当前刷新价格：以本波商店刷新价为基准，每刷新一次 +1（与原版一致，升级面板与商店计数各自独立）
    /// </summary>
    public int RerollPrice
    {
        get
        {
            int basePrice = 5;
            if (LevelManager.Instance != null)
            {
                Stats_Wave wave = LevelManager.Instance.GetCurrentWaveData();
                if (wave != null && wave.shopRefreshPrice > 0) basePrice = wave.shopRefreshPrice;
            }
            return basePrice + rerollCount;
        }
    }

    Player cachedPlayer;

    // 单例初始化（由基类 Awake 在确认本实例唯一后调用）
    protected override void OnInit()
    {
        LoadPool();
    }

    private void OnEnable()
    {
        // 升级立即结算：+1 最大生命 + 待选次数+1（原版规则）
        EventCenter.GetInstance().AddEventListener<int>(XPManager.LevelChangedEvent, OnLevelChanged);
        EventCenter.GetInstance().AddEventListener("OnGameReset", ResetUpgrades);
        EventCenter.GetInstance().AddEventListener("OnStartGame", ResetUpgrades);
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener<int>(XPManager.LevelChangedEvent, OnLevelChanged);
        EventCenter.GetInstance().RemoveEventListener("OnGameReset", ResetUpgrades);
        EventCenter.GetInstance().RemoveEventListener("OnStartGame", ResetUpgrades);
    }

    void LoadPool()
    {
        pool.Clear();
        Stats_Upgrade[] loaded = Resources.LoadAll<Stats_Upgrade>(UpgradeDataPath);
        if (loaded == null || loaded.Length == 0)
        {
            Debug.LogWarning($"UpgradeManager：{UpgradeDataPath} 目录下未找到任何升级词条资产");
            return;
        }
        pool.AddRange(loaded);
        Debug.Log($"UpgradeManager：已加载 {pool.Count} 个升级词条");
    }

    void OnLevelChanged(int newLevel)
    {
        if (suppressLevelChanged) return;

        pendingUpgradeCount++;

        // 原版规则：每次升级立即 +1 最大生命（不用选）
        Player player = GetPlayer();
        if (player != null)
        {
            player.ApplyUpgradeStat(UpgradeStatType.maxHealth, 1f);
        }
    }

    /// <summary>
    /// 读档期间屏蔽等级变化结算：XPManager 重置/恢复等级都会广播 OnLevelChanged，
    /// 不屏蔽会误加待选次数与最大生命（每读一次档涨 1 点最大生命）
    /// </summary>
    public void SetSuppressLevelChanged(bool suppress)
    {
        suppressLevelChanged = suppress;
    }

    /// <summary>
    /// 从存档恢复待选升级次数（读档用，不做任何属性结算）
    /// </summary>
    public void RestorePendingUpgrades(int count)
    {
        pendingUpgradeCount = Mathf.Max(0, count);
        rerollCount = 0;
        currentOffers.Clear();
    }

    void ResetUpgrades()
    {
        pendingUpgradeCount = 0;
        rerollCount = 0;
        currentOffers.Clear();
    }

    /// <summary>
    /// 开启升级阶段（波次结束时由 MyUIManager 调用）：清零刷新计数并抽 4 张卡
    /// </summary>
    public void BeginUpgradePhase()
    {
        rerollCount = 0;
        RollNewOffers();
    }

    /// <summary>
    /// 花金币刷新当前 4 张卡（不消耗升级次数，不改变待选数量）
    /// </summary>
    public bool TryReroll()
    {
        if (currentOffers.Count == 0) return false;

        MoneyManager money = MoneyManager.GetOrCreateInstance();
        if (money == null || !money.TrySpendMoney(RerollPrice))
        {
            Debug.Log($"UpgradeManager：金币不足，刷新需要 {RerollPrice}，当前 {money?.CurrentMoney}");
            return false;
        }

        rerollCount++;
        RollNewOffers();
        return true;
    }

    /// <summary>
    /// 抽 4 张不重复的升级卡（波次结束后由 MyUIManager 调用）
    /// </summary>
    public void RollNewOffers()
    {
        currentOffers.Clear();
        if (pool.Count == 0) LoadPool();
        if (pool.Count == 0) return;

        int level = XPManager.GetOrCreateInstance().CurrentLevel;

        // 洗牌后取前 4 个词条（词条数不足 4 时全部返回）
        List<Stats_Upgrade> shuffled = new List<Stats_Upgrade>(pool);
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }

        int offerCount = Mathf.Min(4, shuffled.Count);
        for (int i = 0; i < offerCount; i++)
        {
            currentOffers.Add(new Offer { stat = shuffled[i], tier = RollTier(level) });
        }
    }

    /// <summary>
    /// 消耗一次升级：应用第 index 张卡的加成。
    /// 还有剩余次数则重抽 4 张；全部选完则广播 OffersFinishedEvent（MyUIManager 收到后开商店）。
    /// </summary>
    public void PickOffer(int index)
    {
        if (index < 0 || index >= currentOffers.Count) return;

        Offer offer = currentOffers[index];
        Player player = GetPlayer();
        if (player != null && offer.stat != null)
        {
            player.ApplyUpgradeStat(offer.stat.statType, offer.stat.GetTierValue(offer.tier));
            Debug.Log($"UpgradeManager：应用升级 {offer.stat.displayName}({offer.stat.statType}) 档位 {offer.tier}");
        }

        pendingUpgradeCount = Mathf.Max(0, pendingUpgradeCount - 1);
        currentOffers.Clear();

        if (HasPendingUpgrades)
        {
            RollNewOffers();
            // 还有剩余次数：把"已应用的加成 + 剩余次数"写成升级阶段存档，
            // 此时退出游戏继续后会回到选增益阶段而不是丢掉已选的加成
            EventCenter.GetInstance().EventTrigger(SaveManager.UpgradePhaseEvent);
        }
        else
        {
            // 全部选完：通知 UI 关闭升级面板并打开商店
            EventCenter.GetInstance().EventTrigger(OffersFinishedEvent);
        }
    }

    /// <summary>
    /// 掷档位（简化原版）：
    /// 固定档：1 级必白、5 级必蓝、10/15/20 级必紫；
    /// 其余等级：红/紫/蓝概率随等级线性上升，剩余为白。
    /// （原版套用商店稀有度公式+幸运乘区，幸运属性做出后再接入）
    /// </summary>
    int RollTier(int level)
    {
        if (level <= 1) return 0;
        if (level == 5) return 1;
        if (level == 10 || level == 15 || level == 20) return 2;

        int roll = Random.Range(0, 100);
        int pRed = Mathf.Clamp((level - 8) * 2, 0, 8);    // 红档：8 级后才有，上限 8%
        int pPurple = Mathf.Clamp((level - 4) * 3, 0, 25);// 紫档：4 级后才有，上限 25%
        int pBlue = Mathf.Clamp(level * 4, 0, 40);        // 蓝档随等级上升，上限 40%

        if (roll < pRed) return 3;
        if (roll < pRed + pPurple) return 2;
        if (roll < pRed + pPurple + pBlue) return 1;
        return 0;
    }

    Player GetPlayer()
    {
        if (cachedPlayer == null) cachedPlayer = FindObjectOfType<Player>();
        return cachedPlayer;
    }
}
