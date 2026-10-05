using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Stats_Enemy:Stats_Character//与怪物本身属性数据有关的SO类
{
    
    public float maxHealth; // 最大生命值
    //public float armor;//护甲
    public float attackPower; // 攻击力
    public float moveSpeed; // 移动速度
    public bool isUnstoppable;//是否免疫击退

}
public enum EnemyStatType 
{
    maxHealth, attackPower, moveSpeed,isUnstoppable
}

public enum EnemyType
{
    Normal, Elite, Boss
}