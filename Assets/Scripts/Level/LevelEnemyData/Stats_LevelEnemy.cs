using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Stats_LevelEnemy", menuName = "CreateLevelEnemyStats")]
public class Stats_LevelEnemy : ScriptableObject//与生成器相关的信息
{
    public string enemyID;//怪物名
    public GameObject enemyGameObject;//怪物预制体
    public string StatID;//使用的敌人数据的StatID，根据这个去读取数据
    [Range(1,10)]public int weight;// 生成权重(生成权重计算方法:该怪权重/Σ该波每个怪的权重)
    public EnemyType enemyType;//敌人类型(小怪,精英,Boss)
    [HideInInspector] public int spawnedCount;//本波已经生成该怪物的数量
    [Range(1, 30)] public int maxCountPerWave;//本波次该敌人的最大生成数量
    
}
