using UnityEngine;

/// <summary>
/// 经验曲线配置 SO：
/// 定义玩家每升一级需要多少经验、等级上限等参数。
/// 经验曲线为线性增长：Level N → Level N+1 需要的经验 = baseXP + (N-1) * xpStep。
/// 例：baseXP=20, xpStep=10 → 1→2 需 20, 2→3 需 30, 3→4 需 40 ...
/// </summary>
[CreateAssetMenu(fileName = "Stats_XP", menuName = "CreateXPStats")]
public class Stats_XP : ScriptableObject
{
    [Header("经验曲线")]
    [Tooltip("1级升到2级需要的基础经验")]
    [Min(0f)] public float baseXP = 20f;

    [Tooltip("每升一级递增的经验值（线性增长步进）")]
    [Min(0f)] public float xpStep = 10f;

    [Tooltip("最大等级（达到后经验不再累加，也不会再触发升级）")]
    [Min(1)] public int maxLevel = 20;

    /// <summary>
    /// 计算从 currentLevel 升到下一级所需的经验值
    /// </summary>
    public float CalcXPNeeded(int currentLevel)
    {
        if (currentLevel >= maxLevel) return float.MaxValue;
        return baseXP + (currentLevel - 1) * xpStep;
    }
}
