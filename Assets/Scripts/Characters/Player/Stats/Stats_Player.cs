using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName ="Stats_Player",menuName ="CreatePlayerStats")]
public class Stats_Player:Stats_Character
{
    
    // ������������

    public float maxHealth; // �������ֵ
    //public float armor; // ����
    //public float hpRegeneration; // ��������
    //public float lifesteal; // ��Ѫ
    //public float dodge; // ����

    // �������
    public float attackPower; // ������
    public float attackSpeed; // �����ٶ�
    //public float critChance; // ������
    //public float critDamage; // �����˺�
    public float range; // ������Χ
    public float projectileSpeed;//����/�ӵ������ٶ�

    // ��������
    public float moveSpeed; // 移动速度
    //public float luck; // 幸运
    //public float xpGain; // 经验获取
    //public float Harvesting;//收获属性

    // 角色选择界面图标路径（相对于 Resources 文件夹，不含扩展名）
    // 图片命名约定：{角色文件夹名}_icon，例如：ArtRes/Characters/Player/Characters/well_rounded/well_rounded_icon
    [Tooltip("角色选择界面的图标路径，相对于 Resources 文件夹，不含扩展名。留空则按 StatID 小写自动拼接为 {id}/{id}_icon")]
    public string iconPath;

    // 游戏内全身外观贴图路径（相对于 Resources 文件夹，不含扩展名）
    // 该贴图画布尺寸需与 Base/potato.png 一致(150x150)且角色主体位置对齐，替换后不会影响动画和腿部位置
    // 例如：ArtRes/Characters/Player/Characters/well_rounded/well_rounded_full
    [Tooltip("游戏内身体贴图路径，相对于 Resources 文件夹，不含扩展名。留空则不更换身体贴图")]
    public string appearancePath;

}

public enum StatType 
{
    StatID, maxHealth,attackPower, attackSpeed, range, projectileSpeed, moveSpeed
}
