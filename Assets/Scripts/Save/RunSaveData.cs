using System;
using System.Collections.Generic;

/// <summary>
/// 对局存档数据（JSON 序列化 DTO）：
/// 引用型资产（角色/道具/武器商品）只存资产名或 StatID，读档时从 Resources 按名找回，
/// 避免 JsonUtility 无法序列化 ScriptableObject 引用。
/// </summary>
[Serializable]
public class RunSaveData
{
    /// <summary>存档阶段：战斗中（该波进行中，读档回到该波开始前的商店阶段）</summary>
    public const int PhaseWave = 0;
    /// <summary>存档阶段：商店中（该波已结束，等待玩家出发进入下一波）</summary>
    public const int PhaseShop = 1;
    /// <summary>存档阶段：升级选增益中（该波已结束，还有待选次数）</summary>
    public const int PhaseUpgrade = 2;

    public int version = 1;//存档格式版本号，便于以后兼容旧档
    public string saveTime;//存档时间（调试用）

    public int phase = PhaseWave;//存档时处于哪个阶段，读档时据此回到对应阶段
    public int pendingUpgrades;//升级阶段剩余待选次数（phase 为 PhaseUpgrade 时有效）
    public int waveNumber;//当前波次号（0 基）
    public string characterID;//当前角色 Stats_Player.StatID
    public float currentHealth;//当前血量
    public int money;//当前金钱
    public int level;//当前等级
    public float xp;//当前经验

    public List<string> itemNames = new List<string>();//已拥有道具（Stats_ItemGoods 资产名）
    public List<WeaponSaveEntry> weapons = new List<WeaponSaveEntry>();//武器槽（空槽不记录）
    public List<UpgradeSaveEntry> upgrades = new List<UpgradeSaveEntry>();//已累计的升级加成
    public List<ShopSlotSaveEntry> shopSlots = new List<ShopSlotSaveEntry>();//商店货架快照（商品/档位/锁定/已售）
}

/// <summary>
/// 单个商店槽位的存档条目：读档回到商店时按 goodsName 从 Resources 找回商品资产
/// </summary>
[Serializable]
public class ShopSlotSaveEntry
{
    public int slotIndex;//槽位下标
    public string goodsName;//商品资产名（Stats_Goods.name）
    public int tier;//档位（0~3，对应 I~IV 级）
    public bool locked;//是否被玩家锁定
    public bool sold;//是否已售出（已售槽位读档后保持空置）
}

/// <summary>
/// 单个武器槽的存档条目
/// </summary>
[Serializable]
public class WeaponSaveEntry
{
    public int slotIndex;//槽位下标
    public string goodsName;//武器商品（Stats_WeaponGoods）资产名
    public int tier;//档位（0~3，对应 I~IV 级）
}

/// <summary>
/// 单条累计升级加成的存档条目
/// </summary>
[Serializable]
public class UpgradeSaveEntry
{
    public string statType;//UpgradeStatType 枚举名（字符串存储，避免枚举值变动坏档）
    public float value;//该属性已累计的加成的总值
}
