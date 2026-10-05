using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//配置关卡信息
[CreateAssetMenu(fileName = "Stats_Wave", menuName = "CreateWaveStats")]
public class Stats_Wave : ScriptableObject
{
    //Enemy相关
    [Range(0,19)]public int waveNumber;//波次序号
    [Range(20,60)]public float waveDuration;//波次持续时间
    [Range(1, 50)]public int maxEnemiesCount;//敌人数量上限
    [Range(0.1f, 3)]public float spawnInterval;//敌人刷新间隔
    [Range(1, 5)] public int spawnCountPerTick;//每次刷新敌人个数
    [Range(0.1f, 3)] public float shineTime;//标记闪烁时间
    public string waveDescription;//波次文字描述
    public bool isEliteWave;//是否精英怪波次
    public bool isBossWave;//是否Boss波次

    [Header("怪物生成信息")]
    public List<Stats_LevelEnemy> enemyPool;//本波次有什么怪物

}





