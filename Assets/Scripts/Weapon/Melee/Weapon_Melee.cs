using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 近战武器父类：按《土豆兄弟》的方式表现近战——
/// 武器从手上按攻击方式真的伸出去 / 扫一圈，沿实际运动轨迹结算伤害，再收回到手上。
///  - Thrust（直刺）：在射程内锁定目标，沿朝向往前刺穿目标并多伸出一段（passThroughDistance），命中沿途所有敌人后收回；
///  - Sweep （横扫）：以玩家为圆心扫过 GetArcAngle() 度的扇形，命中扇形内所有敌人。
/// 射程口径：近战只吃"近战攻击范围"词条（手腕），不吃远程的"眼睛"词条。
/// </summary>
public class Weapon_Melee : WeaponBase
{
    public enum MeleeAttackType
    {
        Thrust,
        Sweep
    }

    [Header("近战攻击参数")]
    [Tooltip("每次挥击对单个敌人造成的伤害")]
    [Min(0)] public int attackPower = 30;

    [Tooltip("挥击扇形张角（度），仅 Sweep 使用；180 表示身前半圆，360 表示四周全打")]
    [Range(10f, 360f)] public float arcAngle = 140f;

    [Header("攻击方式")]
    [Tooltip("Thrust=直线刺出（拳、刀）；Sweep=绕身横扫（棍、狼牙棒）")]
    public MeleeAttackType attackType = MeleeAttackType.Thrust;

    [Tooltip("勾选后每次攻击在 Thrust / Sweep 之间交替（剑）")]
    public bool alternateAttackTypes = false;

    [Header("动作时长")]
    [Tooltip("武器伸到最远点的时间（秒），越小越干脆")]
    [Min(0.01f)] public float thrustOutTime = 0.06f;

    [Tooltip("武器收回到手上的时间（秒）")]
    [Min(0.01f)] public float thrustDuration = 0.14f;

    [Tooltip("横扫扫过整个扇形的时间（秒），仅 Sweep 使用")]
    [Min(0.01f)] public float sweepDuration = 0.18f;

    [Tooltip("直刺判定的半宽（世界单位），越大越容易蹭到贴着刀边的敌人")]
    [Min(0.01f)] public float hitWidth = 0.5f;

    [Header("直刺穿透")]
    [Tooltip("刺到目标后继续往前穿出的距离（世界单位），0 表示停在目标身上")]
    [Min(0f)] public float passThroughDistance = 0.9f;

    [Header("档位数值（I~IV 级，索引 0~3，未配置的维度跳过）")]
    [Tooltip("各档位攻击力")] public int[] tierAttackPower = new int[4];
    [Tooltip("各档位攻击间隔")] public float[] tierFireRate = new float[4];
    [Tooltip("各档位射程")] public float[] tierFireDistance = new float[4];
    [Tooltip("各档位挥击扇形张角")] public float[] tierArcAngle = new float[4];

    // 只读属性：供武器槽弹窗显示数值
    public int AttackPower => attackPower;

    // 近战只吃"近战攻击范围"词条（手腕），不吃远程的眼睛词条
    protected override float PlayerRangeBonus
    {
        get
        {
            var ps = CachedPlayer != null ? CachedPlayer.playerStats : null;
            return ps != null ? ps.rangeMelee : 0f;
        }
    }

    // 武器在槽位中的静止本地坐标（攻击结束后回到这里）
    Vector3 restLocalPosition;
    bool restPositionCached;
    Coroutine attackCoroutine;

    // 本次出手锁定的目标：出手瞬间锁定，这一击一定结算在它身上
    Enemy lockedTarget;

    // 交替攻击时下一次是否为横扫
    bool sweepNext;

    /// <summary>
    /// 本次挥击实际使用的扇形张角：子类可重写以做出不同武器的挥击范围。
    /// 公开给商店等 UI 读取，保证面板显示的就是实战判定用的角度。
    /// </summary>
    public virtual float GetArcAngle()
    {
        return arcAngle;
    }

    /// <summary>
    /// 应用当前档位数值（合成升档时由 SetTier 调用）
    /// </summary>
    protected override void ApplyTierStats()
    {
        int t = Mathf.Clamp(tier, 0, MaxTier);
        if (tierAttackPower != null && tierAttackPower.Length == 4) attackPower = tierAttackPower[t];
        if (tierFireRate != null && tierFireRate.Length == 4) fireRate = tierFireRate[t];
        if (tierFireDistance != null && tierFireDistance.Length == 4) fireDistance = tierFireDistance[t];
        if (tierArcAngle != null && tierArcAngle.Length == 4) arcAngle = tierArcAngle[t];
    }

    void OnEnable()
    {
        // 对象池回收 / 面板切换会中断协程，这里清掉攻击状态，
        // 避免武器被重新激活后永远停在“攻击中”而不再出手
        attackCoroutine = null;
        if (restPositionCached) transform.localPosition = restLocalPosition;
    }

    protected override void Update()
    {
        CacheRestPosition();

        // 攻击过程中完全由协程接管位置/朝向，此时不索敌、不转向，避免动作被打断
        if (attackCoroutine == null)
        {
            RestoreRestPositionIfIdle();
            base.Update();
        }

        // 冷却始终在走（挥击动作期间也计时），保证实际攻击间隔等于面板上的 fireRate
        timeSinceLastShot += Time.deltaTime;

        if (attackCoroutine == null && LevelManager.Instance.IsWaveActive())
        {
            Swing();
        }
    }

    /// <summary>
    /// 第一次进入 Update 时记录武器的静止本地坐标，作为每次攻击的起点/终点。
    /// </summary>
    void CacheRestPosition()
    {
        if (restPositionCached || attackCoroutine != null) return;
        restLocalPosition = transform.localPosition;
        restPositionCached = true;
    }

    /// <summary>
    /// 攻击结束后把武器拉回静止位置，防止被打断后武器停在前面。
    /// </summary>
    void RestoreRestPositionIfIdle()
    {
        if (!restPositionCached) return;
        if (transform.localPosition != restLocalPosition)
        {
            transform.localPosition = restLocalPosition;
        }
    }

    /// <summary>
    /// 挥击：射程内有敌人时按冷却节奏触发一次攻击
    /// </summary>
    protected void Swing()
    {
        // 目标失效就停手：敌人死亡后会被 SetActive(false) 回收进对象池，
        // 引用不为 null，单靠 null 判断会出现“场上没敌人还在挥”的情况
        if (!IsTargetValid(closestEnemy)) return;
        if (timeSinceLastShot < EffectiveFireRate) return;
        timeSinceLastShot = 0f;

        lockedTarget = closestEnemy; // 出手瞬间锁定目标，后续这一击以它为准
        StartAttack();
    }

    /// <summary>
    /// 开始一次攻击：按当前攻击方式选择直刺或横扫。
    /// </summary>
    protected virtual void StartAttack()
    {
        Vector2 toTarget = (Vector2)lockedTarget.transform.position - PlayerPosition;
        if (toTarget.sqrMagnitude <= 0.0001f) return;

        // 出手瞬间把朝向定死，整段动作都沿这个方向
        direction = toTarget.normalized;

        MeleeAttackType type = attackType;
        if (alternateAttackTypes)
        {
            sweepNext = !sweepNext;
            type = sweepNext ? MeleeAttackType.Sweep : MeleeAttackType.Thrust;
        }

        AudioManager.PlaySfx("melee_swing");
        attackCoroutine = type == MeleeAttackType.Sweep
            ? StartCoroutine(SweepRoutine(direction))
            : StartCoroutine(ThrustRoutine(direction));
    }

    /// <summary>
    /// 直刺：出手时已锁定目标，武器沿朝向往前刺，穿过目标后再往前多伸出 passThroughDistance，
    /// 到最远点结算一次沿途伤害，随后收回手上。刺出途中会继续追踪锁定目标，目标移动也照样打到它。
    /// </summary>
    IEnumerator ThrustRoutine(Vector2 worldDir)
    {
        Vector2 dir = worldDir;
        Vector2 endWorld = PlayerPosition + dir * GetThrustReach();

        // 伸出：每帧重新取锁定目标的位置，武器始终朝着它刺过去
        float t = 0f;
        while (t < thrustOutTime)
        {
            t += Time.deltaTime;

            if (TryGetLockedTargetAim(out Vector2 trackDir, out float trackReach))
            {
                dir = trackDir;
                endWorld = PlayerPosition + dir * trackReach;
            }

            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            Vector3 endLocal = WorldToParentLocal(endWorld);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / thrustOutTime));
            transform.localPosition = Vector3.Lerp(restLocalPosition, endLocal, k);
            yield return null;
        }

        // 到位：武器已经穿过目标，停在目标身后 passThroughDistance 处
        Vector3 hitLocal = WorldToParentLocal(endWorld);
        transform.localPosition = hitLocal;

        // 视觉上真的碰到怪了才掉血
        DealThrustDamage(endWorld);

        // 收回
        t = 0f;
        while (t < thrustDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / thrustDuration));
            transform.localPosition = Vector3.Lerp(hitLocal, restLocalPosition, k);
            yield return null;
        }

        transform.localPosition = restLocalPosition;
        attackCoroutine = null;
    }

    /// <summary>
    /// 直刺的落点距离：先到锁定目标的位置（不超过最大射程），再额外穿出 passThroughDistance；
    /// 目标失效或与玩家重合时退回最大射程。
    /// </summary>
    float GetThrustReach()
    {
        if (TryGetLockedTargetAim(out _, out float reach)) return reach;
        return EffectiveFireDistance + passThroughDistance;
    }

    /// <summary>
    /// 取“朝锁定目标”的方向与落点距离（先到目标、再穿出 passThroughDistance）。目标失效时返回 false。
    /// </summary>
    bool TryGetLockedTargetAim(out Vector2 aimDir, out float reach)
    {
        aimDir = direction;
        reach = EffectiveFireDistance + passThroughDistance;

        if (!IsTargetValid(lockedTarget)) return false;

        Vector2 toTarget = (Vector2)lockedTarget.transform.position - PlayerPosition;
        if (toTarget.sqrMagnitude <= 0.0001f) return false;

        aimDir = toTarget.normalized;
        reach = Mathf.Min(toTarget.magnitude, EffectiveFireDistance) + passThroughDistance;
        return true;
    }

    /// <summary>
    /// 横扫：武器以玩家为圆心、按静止时离玩家的距离为半径，扫过扇形张角；
    /// 扫到一半时结算一次扇形范围伤害，随后收回。
    /// </summary>
    IEnumerator SweepRoutine(Vector2 worldDir)
    {
        Vector3 fromPlayer = restLocalPosition - WorldToParentLocal(PlayerPosition);
        float radius = fromPlayer.magnitude;

        float centerAngle = Mathf.Atan2(worldDir.y, worldDir.x) * Mathf.Rad2Deg;
        float halfArc = GetArcAngle() * 0.5f;
        bool dealt = false;

        float t = 0f;
        while (t < sweepDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / sweepDuration));

            // 圆心每帧取玩家当前位置，横扫过程中玩家移动也跟手
            Vector3 centerLocal = WorldToParentLocal(PlayerPosition);
            float angle = centerAngle + Mathf.Lerp(-halfArc, halfArc, k);
            float rad = angle * Mathf.Deg2Rad;
            transform.localPosition = centerLocal + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * radius;
            transform.rotation = Quaternion.Euler(0, 0, angle);

            if (!dealt && k >= 0.5f)
            {
                dealt = true;
                DealSweepDamage(worldDir);
            }
            yield return null;
        }

        // 帧率极低导致循环内没跨过中点时补一次结算，避免出现“挥了但没伤害”
        if (!dealt) DealSweepDamage(worldDir);

        transform.localPosition = restLocalPosition;
        attackCoroutine = null;
    }

    /// <summary>
    /// 直刺判定：从玩家到武器最远点（已穿过锁定目标）的一条线段，
    /// 线段两侧 hitWidth 内的敌人都会被打到。
    /// </summary>
    void DealThrustDamage(Vector2 endWorld)
    {
        List<Enemy> activeEnemies = new List<Enemy>(EnemyManager.Instance.GetActiveEnemies());

        int damage = CalcDamage();
        Vector2 start = PlayerPosition;

        // 锁定目标无条件结算：出手时已锁定，它贴在射程边缘也要吃到这一击
        if (IsTargetValid(lockedTarget)) lockedTarget.Hit(damage);

        foreach (Enemy enemy in activeEnemies)
        {
            if (enemy == null || enemy == lockedTarget) continue;
            if (!enemy.isActiveAndEnabled || enemy.currentHealth <= 0f) continue;
            if (DistancePointToSegment(enemy.transform.position, start, endWorld) > hitWidth) continue;

            enemy.Hit(damage);
        }
    }

    /// <summary>
    /// 横扫判定：以玩家为圆心、射程为半径、GetArcAngle() 为张角的扇形内的所有敌人。
    /// </summary>
    void DealSweepDamage(Vector2 worldDir)
    {
        List<Enemy> activeEnemies = new List<Enemy>(EnemyManager.Instance.GetActiveEnemies());

        int damage = CalcDamage();
        Vector2 center = PlayerPosition;
        float arc = GetArcAngle();
        float halfArc = arc * 0.5f;
        float sqrRange = EffectiveFireDistance * EffectiveFireDistance;

        if (IsTargetValid(lockedTarget)) lockedTarget.Hit(damage);

        foreach (Enemy enemy in activeEnemies)
        {
            if (enemy == null || enemy == lockedTarget) continue;
            if (!enemy.isActiveAndEnabled || enemy.currentHealth <= 0f) continue;

            Vector2 toEnemy = (Vector2)enemy.transform.position - center;
            if (toEnemy.sqrMagnitude > sqrRange) continue;

            // 360 度全向挥击时不需要判断角度
            if (arc < 360f && Vector2.Angle(worldDir, toEnemy) > halfArc) continue;

            enemy.Hit(damage);
        }
    }

    int CalcDamage()
    {
        // 伤害 = 武器面板伤害 × 玩家百分比加成（“三头肌”词条）
        return Mathf.Max(1, Mathf.RoundToInt(attackPower * DamageMultiplier));
    }

    static bool IsTargetValid(Enemy enemy)
    {
        return enemy != null && enemy.isActiveAndEnabled && enemy.currentHealth > 0f;
    }

    Vector2 PlayerPosition
    {
        get
        {
            Player player = CachedPlayer;
            return player != null ? (Vector2)player.transform.position : (Vector2)transform.position;
        }
    }

    Vector3 WorldToParentLocal(Vector3 worldPoint)
    {
        return transform.parent != null ? transform.parent.InverseTransformPoint(worldPoint) : worldPoint;
    }

    /// <summary>
    /// 点到线段的距离，用于直刺的沿途判定。
    /// </summary>
    static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSqr = ab.sqrMagnitude;
        if (lengthSqr <= 0.000001f) return Vector2.Distance(point, a);

        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSqr);
        return Vector2.Distance(point, a + ab * t);
    }
}
