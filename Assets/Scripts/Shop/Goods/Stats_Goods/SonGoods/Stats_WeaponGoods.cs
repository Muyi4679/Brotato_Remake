using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Stats_WeaponGoods", menuName = "CreateGoodsStats_Weapon")]
public class Stats_WeaponGoods :Stats_Goods
{
    [Header("共有特性")]
    public int attackPower;// 攻击力
    public float fireRate;// 射速
    public float fireDistance;// 射程

    [Header("可选特性")]
    public float knockBack;//击退
    public int pierceCount;//穿透次数
    public float critChance;//暴击率


    public override List<string> GetStatsList() 
    {
        List<string> stats = new List<string>();

        // 基础属性必显示
        stats.Add($"伤害:<color=white>{attackPower}</color>");
        stats.Add($"范围:<color=white>{fireDistance}</color>");
        stats.Add($"冷却:<color=white>{fireRate}s</color>");

        // 可选特性，有就加，没有不加
        if (knockBack > 0)
            stats.Add($"击退:<color=white>{knockBack}</color>");
        if (pierceCount > 0)
            stats.Add($"贯通:<color=white>{pierceCount}</color>");
        if (critChance > 0)
            stats.Add($"暴击:<color=white>{critChance * 100}</color>");

        return stats;
    }

    
}
