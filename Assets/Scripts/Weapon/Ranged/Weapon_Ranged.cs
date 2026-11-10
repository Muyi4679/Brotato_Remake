﻿using UnityEngine;

/// <summary>
/// 远程武器：向射程内最近的敌人发射子弹。
/// 支持三种差异化能力，全部由预制体上的数值配置：
/// 1. 多发：bulletCount > 1 时一次发射多颗子弹（霰弹枪）；
/// 2. 散射：spreadAngle 控制多发子弹之间的展开角度，randomSpreadAngle 控制每发的随机抖动（冲锋枪）；
/// 3. 穿透：pierceCount > 0 时子弹命中敌人后继续飞行，可贯穿多个敌人（手里剑）。
/// 同一个子弹预制体可被多把武器复用：开火时会把本武器的伤害、速度、穿透写入生成的子弹。
/// </summary>
public class Weapon_Ranged : WeaponBase
{
    [Header("开火参数")]
    [Tooltip("一次开火发射的子弹数量，霰弹枪可设为 5 之类")]
    [Min(1)] public int bulletCount = 1;

    [Tooltip("多发子弹之间的总展开角度（度），单发时无效")]
    [Min(0f)] public float spreadAngle = 0f;

    [Tooltip("每发子弹额外的随机抖动角度（度），冲锋枪这类高射速武器用")]
    [Min(0f)] public float randomSpreadAngle = 0f;

    [Tooltip("写入子弹的攻击力（覆盖子弹预制体自身的攻击力）")]
    [Min(0)] public int attackPower = 30;

    [Tooltip("写入子弹的飞行速度（0 表示沿用子弹预制体自带的速度）")]
    [Min(0f)] public float bulletSpeed = 15f;

    [Tooltip("子弹可穿透的敌人数，0 表示命中第一个敌人就消失")]
    [Min(0)] public int pierceCount = 0;

    [Header("投掷表现")]
    [Tooltip("开火后暂时隐藏武器贴图的时间（秒），0 表示不隐藏；手里剑这类投掷武器用")]
    [Min(0f)] public float hideSpriteOnShotTime = 0f;

    [Header("档位数值（I~IV 级，索引 0~3，未配置的维度跳过）")]
    [Tooltip("各档位攻击力")] public int[] tierAttackPower = new int[4];
    [Tooltip("各档位攻击间隔")] public float[] tierFireRate = new float[4];
    [Tooltip("各档位射程")] public float[] tierFireDistance = new float[4];
    [Tooltip("各档位一次开火的子弹数")] public int[] tierBulletCount = new int[4];
    [Tooltip("各档位多发子弹的总展开角度")] public float[] tierSpreadAngle = new float[4];
    [Tooltip("各档位子弹穿透数")] public int[] tierPierceCount = new int[4];

    // 只读属性：供武器槽弹窗显示数值
    public int AttackPower => attackPower;
    public int BulletCount => bulletCount;
    public float SpreadAngle => spreadAngle;
    public int PierceCount => pierceCount;

    /// <summary>
    /// 应用当前档位数值（合成升档时由 SetTier 调用）
    /// </summary>
    protected override void ApplyTierStats()
    {
        int t = Mathf.Clamp(tier, 0, MaxTier);
        if (tierAttackPower != null && tierAttackPower.Length == 4) attackPower = tierAttackPower[t];
        if (tierFireRate != null && tierFireRate.Length == 4) fireRate = tierFireRate[t];
        if (tierFireDistance != null && tierFireDistance.Length == 4) fireDistance = tierFireDistance[t];
        if (tierBulletCount != null && tierBulletCount.Length == 4) bulletCount = Mathf.Max(1, tierBulletCount[t]);
        if (tierSpreadAngle != null && tierSpreadAngle.Length == 4) spreadAngle = tierSpreadAngle[t];
        if (tierPierceCount != null && tierPierceCount.Length == 4) pierceCount = tierPierceCount[t];
    }

    // 武器贴图渲染器（首次隐藏时缓存）以及恢复显示的绝对时间
    SpriteRenderer[] weaponRenderers;
    float spriteShowTime = -1f;
    bool spriteHidden;

    protected override void Update()
    {
        base.Update();
        RefreshShotVisual();
        if (LevelManager.Instance.IsWaveActive())
        { Shooting(); }
    }

    /// <summary>
    /// 到时间后把开火时隐藏的武器贴图重新显示出来（用绝对时间判定，武器中途被回收也不会一直隐身）
    /// </summary>
    void RefreshShotVisual()
    {
        if (!spriteHidden) return;
        if (Time.time >= spriteShowTime)
        {
            SetWeaponSpriteVisible(true);
            spriteHidden = false;
        }
    }

    /// <summary>
    /// 开火瞬间的表现：投掷类武器在扔出去后暂时让手里的武器消失
    /// </summary>
    protected virtual void OnShot()
    {
        if (hideSpriteOnShotTime <= 0f) return;
        SetWeaponSpriteVisible(false);
        spriteHidden = true;
        spriteShowTime = Time.time + hideSpriteOnShotTime;
    }

    void SetWeaponSpriteVisible(bool visible)
    {
        if (weaponRenderers == null || weaponRenderers.Length == 0)
        {
            weaponRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        }
        foreach (SpriteRenderer r in weaponRenderers)
        {
            if (r != null) r.enabled = visible;
        }
    }

    protected void Shooting() //开火
    {
        // 目标失效就立刻停火：敌人死亡后会被 SetActive(false) 回收进对象池，
        // 引用不为 null，只有靠 isActiveAndEnabled / 血量才能识别出来
        if (closestEnemy == null || !closestEnemy.isActiveAndEnabled || closestEnemy.currentHealth <= 0f)
        {
            return;
        }
        timeSinceLastShot += Time.deltaTime;
        if (timeSinceLastShot >= EffectiveFireRate)
        {
            Shoot();
            timeSinceLastShot = 0;
        }

    }

    protected virtual void Shoot()
    {
        if (bulletGameObject == null)
        {
            Debug.LogError($"{gameObject.name}：未配置子弹预制体（bulletGameObject）！");
            return;
        }

        // 子弹名取预制体自身名字（同名子弹共用同一个对象池），不再硬编码某一种子弹
        string bulletName = bulletGameObject.name;
        int count = Mathf.Max(1, bulletCount);

        for (int i = 0; i < count; i++)
        {
            Vector2 shootDirection = GetShootDirection(i, count);

            CreateManager.GetInstance().CreateBullet(bulletName, bulletGameObject, muzzlePosition.position, shootDirection, (bullet) =>
            {
                // 让子弹朝向自己的飞行方向（多发射击时每发朝向不同）
                float angle = Mathf.Atan2(shootDirection.y, shootDirection.x) * Mathf.Rad2Deg;
                bullet.transform.rotation = Quaternion.Euler(0, 0, angle);
                ApplyBulletStats(bullet);
            });
        }

        OnShot();
        AudioManager.PlaySfx("shoot");
    }

    /// <summary>
    /// 计算第 index 发子弹的发射方向：
    /// 多发时在整个 spreadAngle 内均匀展开，再叠加每发的随机抖动。
    /// </summary>
    protected virtual Vector2 GetShootDirection(int index, int total)
    {
        float angle = 0f;

        if (total > 1 && spreadAngle > 0f)
        {
            angle += Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, index / (float)(total - 1));
        }

        if (randomSpreadAngle > 0f)
        {
            angle += Random.Range(-randomSpreadAngle * 0.5f, randomSpreadAngle * 0.5f);
        }

        float rad = angle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(
            direction.x * Mathf.Cos(rad) - direction.y * Mathf.Sin(rad),
            direction.x * Mathf.Sin(rad) + direction.y * Mathf.Cos(rad));
        return dir.normalized;
    }

    /// <summary>
    /// 把本武器的伤害、速度、穿透写入刚生成的子弹，
    /// 这样多把武器可以共用同一个子弹预制体，各自数值仍然独立。
    /// </summary>
    protected virtual void ApplyBulletStats(GameObject bullet)
    {
        Projectile projectile = bullet.GetComponent<Projectile>();
        if (projectile != null && attackPower > 0)
        {
            // 写入子弹的伤害 = 武器面板伤害 × 玩家百分比伤害加成（"三头肌"词条）
            projectile.attackPower = Mathf.Max(1, Mathf.RoundToInt(attackPower * DamageMultiplier));
        }

        DirectlyMoveProjectile moveProjectile = bullet.GetComponent<DirectlyMoveProjectile>();
        if (moveProjectile != null)
        {
            if (bulletSpeed > 0f) moveProjectile.moveSpeed = bulletSpeed;
            moveProjectile.pierceCount = pierceCount;
        }
    }
}
