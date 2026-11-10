using UnityEngine;

/// <summary>
/// 金钱掉落物配置 SO：把 MoneyPickup 上的数值参数抽成可配置资产，
/// 便于做出多种掉落金钱（如普通小钱、高价值大钱、吸附更快的特殊钱等）。
/// 资产放在 Resources/ScriptableObject/Money 目录下，由各金钱预制体直接引用。
/// </summary>
[CreateAssetMenu(fileName = "Stats_Money", menuName = "CreateMoneyStats")]
public class Stats_Money : ScriptableObject
{
    [Header("拾取设置")]
    [Tooltip("拾取该金钱后增加的金钱数量")]
    [Min(0)] public int moneyValue = 1; // 每个金钱的价值（普通钱为 1，特殊钱可配更大值）

    [Tooltip("进入该距离后直接拾取")]
    [Min(0f)] public float pickupDistance = 1.2f; // 直接拾取距离

    [Tooltip("进入该距离后开始被玩家吸附（建议大于拾取距离）")]
    [Min(0f)] public float magnetDistance = 3f; // 开始吸附的距离

    [Tooltip("吸附飞行速度")]
    [Min(0f)] public float magnetSpeed = 9f; // 吸附飞行速度
}
