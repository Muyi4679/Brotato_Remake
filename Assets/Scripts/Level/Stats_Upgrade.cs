using UnityEngine;

/// <summary>
/// 升级词条目标属性类型（对应 Stats_Player 中已存在/可生效的字段）
/// </summary>
public enum UpgradeStatType
{
    maxHealth,      // 最大生命（心脏）
    moveSpeed,      // 移动速度（腿）
    hpRegeneration, // 生命再生（肺）
    attackSpeed,    // 攻击速度（反射）
    range,          // 攻击范围（眼睛）
    percentDamage,  // 百分比伤害（三头肌）
    attackPower,    // 攻击力（道具用；追加在末尾，避免影响已有词条的序列化值）
    projectileSpeed,// 子弹速度（道具用）
    rangeMelee,     // 近战攻击范围（手腕；追加在末尾，已有存档按字符串解析不受影响）
}

/// <summary>
/// 升级词条 SO：
/// 一个资产代表一种属性词条，内含四档数值（白/蓝/紫/红）。
/// 数值参考原版 Brotato，每张升级卡只加单一属性。
/// </summary>
[CreateAssetMenu(fileName = "Stats_Upgrade", menuName = "CreateUpgradeStats")]
public class Stats_Upgrade : ScriptableObject
{
    [Header("基本信息")]
    [Tooltip("词条ID（用于存档/日志，如 Upgrade_Heart）")]
    public string upgradeID;

    [Tooltip("卡片上显示的部位名（原版用身体部位代称属性，如 心脏/腿/肺）")]
    public string displayName;

    [Tooltip("属性名（描述用，如 最大生命）")]
    public string statName;

    [Tooltip("图标路径（相对于 Resources 文件夹，不含扩展名）")]
    public string iconPath;

    [Header("加成内容")]
    [Tooltip("目标属性类型")]
    public UpgradeStatType statType;

    [Tooltip("四档数值：索引 0~3 对应 白/蓝/紫/红")]
    public float[] tierValues = new float[4] { 1f, 2f, 3f, 4f };

    [Tooltip("数值是否按百分比展示（如 攻击速度 +5%）")]
    public bool isPercentValue;

    /// <summary>
    /// 获取指定档位（0~3）的加成描述，如 "+3 最大生命" / "+5% 攻击速度"
    /// </summary>
    public string GetDescription(int tierIndex)
    {
        float v = GetTierValue(tierIndex);
        string numText = isPercentValue ? $"+{v * 100f:0}%" : $"+{v:0.#}";
        return $"{numText} {statName}";
    }

    /// <summary>
    /// 获取指定档位（0~3）的数值，越界时取最近的合法档位
    /// </summary>
    public float GetTierValue(int tierIndex)
    {
        if (tierValues == null || tierValues.Length == 0) return 0f;
        tierIndex = Mathf.Clamp(tierIndex, 0, tierValues.Length - 1);
        return tierValues[tierIndex];
    }
}
