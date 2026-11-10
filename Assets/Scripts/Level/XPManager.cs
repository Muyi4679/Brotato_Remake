using UnityEngine;

/// <summary>
/// 经验 + 等级管理器（Phase 1 版本）：
/// 1. 监听 OnMoneyCollected 事件，拾取金钱时按该金钱的价值（moneyValue）给玩家加经验
///    （与原版一致：经验和金钱同源，击杀敌人只掉钱，拾取金钱才加经验）；
/// 2. 经验满后自动升级，当前阶段只广播 OnLevelChanged 通知 UI（升级面板留到 Phase 2）；
/// 3. 监听 OnGameReset/OnStartGame 重置经验和等级；
/// 4. 经验曲线参数由 Stats_XP SO 配置，支持策划调参。
/// 本组件挂在场景 Managers 物体下，单例规则与退出播放防护统一由 MonoBaseManager 提供。
/// </summary>
public class XPManager : MonoBaseManager<XPManager>
{
    [Header("经验配置")]
    [Tooltip("经验曲线配置资产")]
    public Stats_XP xpStats;

    // 事件名常量（与 MoneyManager 等保持同风格，不暴露到 Inspector 避免误改）
    public const string XPChangedEvent = "OnXPChanged";
    public const string LevelChangedEvent = "OnLevelChanged";

    // 运行时状态
    public int CurrentLevel { get; private set; } = 1;
    public float CurrentXP { get; private set; } = 0f;
    public float XPNeededForNextLevel { get; private set; } = 20f;

    protected override void OnInit()
    {
        // 尝试自动加载经验曲线配置（路径由用户指定）
        if (xpStats == null)
        {
            xpStats = Resources.Load<Stats_XP>("ScriptableObject/Character/Player/UpgradeStats/Stats_XP_Default");
            if (xpStats == null)
            {
                Debug.LogWarning("XPManager：未配置 xpStats，也未在 UpgradeStats 目录下找到默认配置，将使用硬编码兜底值");
            }
        }
        ResetXP();
    }

    private void OnEnable()
    {
        // 拾取金钱：经验系统自己监听拾取事件，MoneyPickup/MoneyManager 不知道经验系统（事件解耦约定）
        EventCenter.GetInstance().AddEventListener<MoneyPickup>("OnMoneyCollected", OnMoneyCollectedForXP);
        // 游戏重置：经验归零，等级回到 1
        EventCenter.GetInstance().AddEventListener("OnGameReset", ResetXP);
        EventCenter.GetInstance().AddEventListener("OnStartGame", ResetXP);
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener<MoneyPickup>("OnMoneyCollected", OnMoneyCollectedForXP);
        EventCenter.GetInstance().RemoveEventListener("OnGameReset", ResetXP);
        EventCenter.GetInstance().RemoveEventListener("OnStartGame", ResetXP);
    }

    /// <summary>
    /// 金钱拾取事件处理：拾取金钱时给予等值经验（经验值 = 该金钱的 moneyValue），
    /// 大钱（moneyValue 更大）给的经验也更多。
    /// </summary>
    private void OnMoneyCollectedForXP(MoneyPickup moneyPickup)
    {
        if (moneyPickup == null || moneyPickup.moneyStats == null) return;

        AddXP(moneyPickup.moneyStats.moneyValue);
    }

    /// <summary>
    /// 给玩家增加经验值。
    /// 经验满时自动升级，一次加太多经验会连升多级（用 while 循环处理）。
    /// 升级时广播 OnLevelChanged（Phase 2 会在这里暂停游戏并弹出三选一面板）。
    /// </summary>
    public void AddXP(float amount)
    {
        if (xpStats == null) return;
        if (CurrentLevel >= xpStats.maxLevel) return;
        if (amount <= 0) return;

        CurrentXP += amount;

        // 通知 UI 更新经验条
        EventCenter.GetInstance().EventTrigger<float, float>(XPChangedEvent, CurrentXP, XPNeededForNextLevel);

        // 循环处理连升多级
        while (CurrentXP >= XPNeededForNextLevel && CurrentLevel < xpStats.maxLevel)
        {
            CurrentXP -= XPNeededForNextLevel;
            CurrentLevel++;
            UpdateXPNeeded();

            Debug.Log($"XPManager：升级！当前等级 {CurrentLevel}，下一级需要 {XPNeededForNextLevel} 经验");
            AudioManager.PlaySfx("level_up");

            // 通知 UI 更新等级
            EventCenter.GetInstance().EventTrigger<int>(LevelChangedEvent, CurrentLevel);
        }

        // 升级后经验条也要更新一次（CurrentXP 已减去升级消耗）
        EventCenter.GetInstance().EventTrigger<float, float>(XPChangedEvent, CurrentXP, XPNeededForNextLevel);
    }

    /// <summary>
    /// 重置经验和等级到初始状态，供 OnGameReset/OnStartGame 调用
    /// </summary>
    public void ResetXP()
    {
        CurrentLevel = 1;
        CurrentXP = 0f;
        UpdateXPNeeded();
        EventCenter.GetInstance().EventTrigger<float, float>(XPChangedEvent, 0f, XPNeededForNextLevel);
        EventCenter.GetInstance().EventTrigger<int>(LevelChangedEvent, CurrentLevel);
    }

    /// <summary>
    /// 从存档恢复等级与经验（不触发升级结算，仅恢复数值并刷新 UI），供 SaveManager 调用
    /// </summary>
    public void RestoreState(int level, float xp)
    {
        CurrentLevel = Mathf.Max(1, level);
        CurrentXP = Mathf.Max(0f, xp);
        UpdateXPNeeded();
        EventCenter.GetInstance().EventTrigger<float, float>(XPChangedEvent, CurrentXP, XPNeededForNextLevel);
        EventCenter.GetInstance().EventTrigger<int>(LevelChangedEvent, CurrentLevel);
    }

    private void UpdateXPNeeded()
    {
        XPNeededForNextLevel = xpStats != null ? xpStats.CalcXPNeeded(CurrentLevel) : 20f + (CurrentLevel - 1) * 10f;
    }
}
