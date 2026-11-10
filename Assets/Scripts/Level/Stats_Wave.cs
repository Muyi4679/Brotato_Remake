using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 波次配置信息
[CreateAssetMenu(fileName = "Stats_Wave", menuName = "CreateWaveStats")]
public class Stats_Wave : ScriptableObject
{
    [Header("波次基础信息")]
    [Range(0, 19)] public int waveNumber; // 波次编号
    [Range(20, 60)] public float waveDuration; // 该波持续时间（秒）
    [Range(1, 50)] public int maxEnemiesCount; // 同屏敌人最大数量
    [Range(0.1f, 8)] public float spawnInterval; // 刷怪间隔（秒）
    [Range(1, 5)] public int spawnCountPerTick; // 每次刷怪生成的敌人个数
    [Range(0.1f, 3)] public float shineTime; // 出生预警标记持续时间（秒）
    public string waveDescription; // 波次描述文字
    public bool isEliteWave; // 是否精英波次
    public bool isBossWave; // 是否 Boss 波次

    [Header("回合结束商店设置")]
    [Min(0)] public int shopRefreshPrice = 10; // 该回合结束进入商店后，刷新一次商店需要的金钱

    [Header("该波可刷的敌人信息")]
    public List<Stats_Enemy> enemyPool; // 该波会刷哪些敌人（直接引用敌人配置资产）
}
