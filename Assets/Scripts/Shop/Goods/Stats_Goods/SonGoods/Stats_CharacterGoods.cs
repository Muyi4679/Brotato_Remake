using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 角色类商品：商店刷新时出售的“土豆角色”，购买后直接把玩家当前角色替换为该角色。
/// 商品只保存商业信息（名称/价格/图标/描述/对应角色 ID），角色数值仍由对应的 Stats_Player 资产维护。
/// </summary>
[CreateAssetMenu(fileName = "Stats_CharacterGoods", menuName = "CreateGoodsStats_Character")]
public class Stats_CharacterGoods : Stats_Goods
{
    [Tooltip("对应 Stats_Player 资产的 StatID")]
    public string characterStatID;

    /// <summary>
    /// 取对应的角色数值资产（不存在时返回 null）
    /// </summary>
    public Stats_Player GetCharacterStats()
    {
        if (CharacterDataManager.Instance == null) return null;
        return CharacterDataManager.Instance.GetCharacterDataByID(characterStatID) as Stats_Player;
    }

    public override List<string> GetStatsList(int tier)
    {
        List<string> stats = new List<string>();
        Stats_Player data = GetCharacterStats();
        if (data == null) return stats;

        stats.Add($"生命:<color=white>{data.maxHealth}</color>");
        stats.Add($"移速:<color=white>{data.moveSpeed}</color>");
        if (data.attackSpeed != 0f)
            stats.Add($"攻速:<color=white>{data.attackSpeed * 100f:0.#}%</color>");
        if (data.range != 0f)
            stats.Add($"范围:<color=white>{data.range}</color>");
        if (data.hpRegeneration != 0f)
            stats.Add($"再生:<color=white>{data.hpRegeneration}/s</color>");
        if (data.percentDamage != 0f)
            stats.Add($"伤害:<color=white>{data.percentDamage * 100f:0.#}%</color>");
        return stats;
    }
}
