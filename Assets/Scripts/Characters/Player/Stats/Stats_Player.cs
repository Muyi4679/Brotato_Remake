using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName ="Stats_Player",menuName ="CreatePlayerStats")]
public class Stats_Player:Stats_Character
{

    // 生存类属性

    public float maxHealth; // 最大生命值
    //public float armor; // 护甲
    public float hpRegeneration; // 生命再生（每秒恢复量，升级词条"肺"）
    //public float lifesteal; // 吸血
    //public float dodge; // 闪避

    // 攻击类属性
    public float attackPower; // 攻击力
    public float attackSpeed; // 攻击速度（百分比加成，0.1 = +10%，升级词条"反射"）
    //public float critChance; // 暴击率
    //public float critDamage; // 暴击伤害
    public float range; // 远程攻击范围（叠加到远程武器 fireDistance 上，升级词条"眼睛"）
    public float rangeMelee; // 近战攻击范围（叠加到近战武器上，升级词条"手腕"，收益约为远程的一半）
    public float projectileSpeed;//子弹/导弹等的飞行速度
    public float percentDamage; // 百分比伤害（0.05 = +5%，升级词条"三头肌"）

    // 移动类属性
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

    [Tooltip("角色选择界面显示的名字（中文）；留空则显示 StatID")]
    public string displayName;

    // 只在商店作为角色商品出现，不进入开局角色选择界面
    [Tooltip("勾选后不在开局角色选择界面显示，只作为商店角色商品出现")]
    public bool isShopOnly;

}

public enum StatType
{
    StatID, maxHealth, attackPower, attackSpeed, range, projectileSpeed, moveSpeed, hpRegeneration, percentDamage
}
