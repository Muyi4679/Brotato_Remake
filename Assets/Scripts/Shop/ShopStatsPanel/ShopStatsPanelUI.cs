using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店主属性面板：显示 Player 当前 Stats_Player 中的主属性
/// 属性行在场景 Hierarchy 中预创建（Rows 节点下以 Row_ 开头的物体），运行时不生成
/// 行命名格式：Row_{StatType}，每行下必须有 NameText 和 ValueText 两个子物体
/// </summary>
public class ShopStatsPanelUI : MonoBehaviour
{
    //运行时收集的属性行
    private class StatRow { public StatType type; public Text valueText; }
    private List<StatRow> rows = new List<StatRow>();
    private Player player;

    private void Awake() => CollectRows();

    private void OnEnable()
    {
        // 商店换人后立即刷新属性面板（面板打开着，仅 OnEnable 刷新不够）
        EventCenter.GetInstance().AddEventListener(Player.CharacterSwappedEvent, RefreshStats);
        RefreshStats();
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener(Player.CharacterSwappedEvent, RefreshStats);
    }

    //收集 Rows 下所有 Row_ 开头的属性行
    private void CollectRows()
    {
        Transform rowsRoot = transform.Find("Rows");
        if (rowsRoot == null)
        {
            Debug.LogError("ShopStatsPanelUI: 未找到 Rows 节点，请检查 StatsPanel 层级");
            return;
        }
        foreach (Transform child in rowsRoot)
        {
            if (!child.name.StartsWith("Row_")) continue;
            if (!System.Enum.TryParse(child.name.Substring(4), out StatType type))
            {
                Debug.LogWarning($"ShopStatsPanelUI: 无法解析属性行 {child.name} 的属性类型");
                continue;
            }
            Transform vt = child.Find("ValueText");
            Text valueText = vt != null ? vt.GetComponent<Text>() : null;
            if (valueText == null)
            {
                Debug.LogWarning($"ShopStatsPanelUI: {child.name} 下未找到 ValueText（Text 组件）");
                continue;
            }
            rows.Add(new StatRow { type = type, valueText = valueText });
        }
    }

    //刷新所有属性行的数值（面板每次打开时自动调用）
    public void RefreshStats()
    {
        if (player == null) player = FindObjectOfType<Player>();
        if (player == null || player.playerStats == null) return;
        Stats_Player stats = player.playerStats;

        foreach (StatRow row in rows)
        {
            float value = GetStatValue(stats, row.type);
            row.valueText.text = FormatValue(value);
            row.valueText.color = value > 0 ? new Color(0.42f, 0.79f, 0.31f) : Color.white;//有数值显绿色，0 显白色
        }
    }

    //按属性类型读取数值
    private float GetStatValue(Stats_Player stats, StatType type)
    {
        switch (type)
        {
            case StatType.maxHealth: return stats.maxHealth;
            case StatType.attackPower: return stats.attackPower;
            case StatType.attackSpeed: return stats.attackSpeed;
            case StatType.range: return stats.range;
            case StatType.projectileSpeed: return stats.projectileSpeed;
            case StatType.moveSpeed: return stats.moveSpeed;
            case StatType.hpRegeneration: return stats.hpRegeneration;
            case StatType.percentDamage: return stats.percentDamage;
            default: return 0f;
        }
    }

    //整数不带小数点，小数保留 1 位
    private string FormatValue(float v)
    {
        return Mathf.Approximately(v, Mathf.Floor(v)) ? ((int)v).ToString() : v.ToString("0.0");
    }
}
