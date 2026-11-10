using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌人配置 SO：同时包含战斗属性与波次刷怪配置（原 Stats_LevelEnemy 已合并进来）。
/// 波次数据（Stats_Wave.enemyPool）直接引用本类型资产。
/// </summary>
public class Stats_Enemy : Stats_Character
{
    [Header("战斗属性")]
    public float maxHealth; // 最大生命值
    public float attackPower; // 攻击力
    public float moveSpeed; // 移动速度
    public bool isUnstoppable; // 是否不可阻挡

    [Header("波次刷怪配置")]
    public string enemyID; // 敌人种类 ID（对象池键值与实例命名使用，同种类不同数值变体可共用）
    public GameObject enemyGameObject; // 敌人预制体引用
    [Range(1, 10)] public int weight = 5; // 刷怪权重（生成概率 = 该权重 / 所有可刷敌人的权重之和）
    public EnemyType enemyType = EnemyType.Normal; // 敌人类型（普通、精英、Boss）
    [Range(1, 30)] public int maxCountPerWave = 10; // 每波该敌人的同屏最大存活数量
    [HideInInspector] public int spawnedCount; // 当前波次已生成且仍存活的数量（运行时计数，不在 Inspector 显示）

    [Header("金钱掉落")]
    [Tooltip("死亡时掉落金钱的最小数量（每个金钱拾取后 +1）")]
    [Min(0)] public int minMoneyDrop = 1; // 死亡掉落金钱数量下限（含）
    [Tooltip("死亡时掉落金钱的最大数量（每个金钱拾取后 +1）")]
    [Min(0)] public int maxMoneyDrop = 3; // 死亡掉落金钱数量上限（含）
    // 注意：经验不再由敌人死亡直接给予，而是拾取金钱时按金钱价值获得（见 XPManager）
}

public enum EnemyStatType
{
    maxHealth, attackPower, moveSpeed, isUnstoppable
}

public enum EnemyType
{
    Normal, Elite, Boss
}
