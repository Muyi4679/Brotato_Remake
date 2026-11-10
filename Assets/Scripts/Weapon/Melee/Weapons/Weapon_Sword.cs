using UnityEngine;

/// <summary>
/// 具体近战武器：剑。
/// 在 Weapon_Melee 的标准扇形挥击基础上，剑的特色是“大范围横扫”：
/// 实际挥击张角 = 基础张角 arcAngle + 额外张角 extraArcAngle（上限 360 度）。
/// 后续新增近战武器（砍刀、长矛、锤子等）可直接继承 Weapon_Melee，
/// 或再继承本类重写 GetArcAngle() 做出不同的挥击范围。
/// </summary>
public class Weapon_Sword : Weapon_Melee
{
    [Header("剑的特色")]
    [Tooltip("横扫时在基础扇形上额外增加的张角（度）")]
    [Min(0f)] public float extraArcAngle = 20f;

    public override float GetArcAngle()
    {
        return Mathf.Min(360f, arcAngle + extraArcAngle);
    }
}
