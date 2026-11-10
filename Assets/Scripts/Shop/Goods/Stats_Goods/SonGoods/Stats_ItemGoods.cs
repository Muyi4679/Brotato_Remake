using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 道具的一条属性加成。数值可正可负，百分比类属性（攻速/百分比伤害）填小数（0.1 = +10%）。
/// </summary>
[System.Serializable]
public class ItemStatModifier
{
    public UpgradeStatType statType;
    public float value;
}

/// <summary>
/// 道具类商品：购买后永久加入玩家背包，并把加成立即写入角色属性。
/// 与角色/武器不同，道具没有对应预制体，只靠属性加成生效。
/// </summary>
[CreateAssetMenu(fileName = "Stats_ItemGoods", menuName = "CreateGoodsStats_Item")]
public class Stats_ItemGoods : Stats_Goods
{
    [Header("属性加成（可多条，数值可为负）")]
    public ItemStatModifier[] statModifiers;

    // 档位倍率：I~IV 级的属性加成倍数（高级道具的加成按此放大）
    static readonly float[] tierValueMultipliers = { 1f, 1.5f, 2f, 2.5f };
    // 档位倍率：I~IV 级的售价倍数
    static readonly float[] tierPriceMultipliers = { 1f, 1.8f, 3f, 4.5f };

    /// <summary>
    /// 指定档位的属性加成倍数：I 级 1 倍、II 级 1.5 倍、III 级 2 倍、IV 级 2.5 倍。
    /// </summary>
    public static float TierValueMultiplier(int tier)
    {
        return tierValueMultipliers[Mathf.Clamp(tier, 0, tierValueMultipliers.Length - 1)];
    }

    /// <summary>
    /// 指定档位的售价倍数：I 级 1 倍、II 级 1.8 倍、III 级 3 倍、IV 级 4.5 倍。
    /// </summary>
    public static float TierPriceMultiplier(int tier)
    {
        return tierPriceMultipliers[Mathf.Clamp(tier, 0, tierPriceMultipliers.Length - 1)];
    }

    public override List<string> GetStatsList(int tier)
    {
        List<string> stats = new List<string>();
        if (statModifiers == null) return stats;

        float multiplier = TierValueMultiplier(tier);
        foreach (ItemStatModifier modifier in statModifiers)
        {
            if (modifier == null || modifier.value == 0f) continue;
            stats.Add(FormatModifier(modifier, modifier.value * multiplier));
        }
        return stats;
    }

    /// <summary>
    /// 格式化成卡片上显示的一行，统一为"属性名:数值"，如 "最大生命:+5" / "攻击速度:+10%"
    /// （与武器/角色商品的 "伤害:12" 格式保持一致）
    /// </summary>
    static string FormatModifier(ItemStatModifier modifier, float value)
    {
        string sign = value > 0f ? "+" : "";
        string statName = GetStatName(modifier.statType);
        if (modifier.statType == UpgradeStatType.attackSpeed || modifier.statType == UpgradeStatType.percentDamage
            || modifier.statType == UpgradeStatType.projectileSpeed)
        {
            return $"{statName}:<color=white>{sign}{value * 100f:0.#}%</color>";
        }
        return $"{statName}:<color=white>{sign}{value:0.##}</color>";
    }

    static string GetStatName(UpgradeStatType type)
    {
        switch (type)
        {
            case UpgradeStatType.maxHealth: return "最大生命";
            case UpgradeStatType.moveSpeed: return "移动速度";
            case UpgradeStatType.hpRegeneration: return "生命再生";
            case UpgradeStatType.attackSpeed: return "攻击速度";
            case UpgradeStatType.range: return "远程攻击范围";
            case UpgradeStatType.rangeMelee: return "近战攻击范围";
            case UpgradeStatType.percentDamage: return "百分比伤害";
            case UpgradeStatType.attackPower: return "攻击力";
            case UpgradeStatType.projectileSpeed: return "子弹速度";
            default: return type.ToString();
        }
    }
}
