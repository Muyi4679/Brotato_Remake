using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 武器类商品数据：只保存商业信息（名称/价格/图标/描述）。
/// 战斗数值的唯一来源是武器预制体（goodsGameObject）上的 WeaponBase/Weapon_Melee/Weapon_Ranged 组件，
/// 商店面板展示时直接读预制体，避免 SO 与预制体存两份数值产生漂移。
/// </summary>
[CreateAssetMenu(fileName = "Stats_WeaponGoods", menuName = "CreateGoodsStats_Weapon")]
public class Stats_WeaponGoods : Stats_Goods
{
    public override List<string> GetStatsList(int tier)
    {
        List<string> stats = new List<string>();

        // 从武器预制体上读真实战斗数值
        WeaponBase weapon = goodsGameObject != null ? goodsGameObject.GetComponent<WeaponBase>() : null;
        if (weapon == null)
        {
            return stats; // 未配置武器预制体时只显示描述
        }

        int t = Mathf.Clamp(tier, 0, WeaponBase.MaxTier);
        Weapon_Melee melee = weapon as Weapon_Melee;
        Weapon_Ranged ranged = weapon as Weapon_Ranged;

        int attackPower = 0;
        float fireDistance = weapon.FireDistance;
        float fireRate = weapon.FireRate;

        // 展示的是"购买后实际得到的档位"数值，而不是预制体上的 I 级基础值
        if (melee != null)
        {
            attackPower = ReadTierValue(melee.tierAttackPower, melee.attackPower, t);
            fireDistance = ReadTierValue(melee.tierFireDistance, fireDistance, t);
            fireRate = ReadTierValue(melee.tierFireRate, fireRate, t);
        }
        else if (ranged != null)
        {
            attackPower = ReadTierValue(ranged.tierAttackPower, ranged.attackPower, t);
            fireDistance = ReadTierValue(ranged.tierFireDistance, fireDistance, t);
            fireRate = ReadTierValue(ranged.tierFireRate, fireRate, t);
        }

        // 基础属性必显示
        stats.Add($"伤害:<color=white>{attackPower}</color>");
        stats.Add($"范围:<color=white>{fireDistance}</color>");
        stats.Add($"冷却:<color=white>{fireRate}s</color>");

        // 近战：显示实战使用的扇形张角（剑等子类会重写 GetArcAngle）
        if (melee != null)
        {
            stats.Add($"横扫:<color=white>{Mathf.RoundToInt(melee.GetArcAngle())}\u00B0</color>");
        }
        // 远程：多发、贯通有值才显示
        else if (ranged != null)
        {
            int bulletCount = ReadTierValue(ranged.tierBulletCount, ranged.bulletCount, t);
            int pierceCount = ReadTierValue(ranged.tierPierceCount, ranged.pierceCount, t);
            if (bulletCount > 1)
                stats.Add($"弹数:<color=white>{bulletCount}</color>");
            if (pierceCount > 0)
                stats.Add($"贯通:<color=white>{pierceCount}</color>");
        }

        return stats;
    }

    // 档位数组未配置（长度不足或该项为 0）时退回预制体的基础值
    static int ReadTierValue(int[] tierValues, int fallback, int t)
    {
        return tierValues != null && tierValues.Length == 4 && tierValues[t] > 0 ? tierValues[t] : fallback;
    }

    static float ReadTierValue(float[] tierValues, float fallback, int t)
    {
        return tierValues != null && tierValues.Length == 4 && tierValues[t] > 0f ? tierValues[t] : fallback;
    }
}
