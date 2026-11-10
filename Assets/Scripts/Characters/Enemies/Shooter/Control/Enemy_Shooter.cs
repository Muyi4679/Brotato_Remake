using UnityEngine;

/// <summary>
/// 远程射手：与玩家保持固定距离，停下来周期性向玩家发射敌人专用的子弹。
/// 子弹使用单独的预制体/脚本，不与玩家子弹共用，避免伤害参数互相污染。
/// </summary>
public class Enemy_Shooter : Enemy
{
    [Header("走位参数")]
    [Tooltip("希望与玩家保持的距离")]
    [Min(0f)] public float preferredDistance = 7f;

    [Tooltip("保持距离的死区宽度：距离偏离超过该值才会移动")]
    [Min(0f)] public float keepDistanceTolerance = 1f;

    [Header("开火参数")]
    [Tooltip("敌人子弹预制体（不要和玩家子弹共用）")]
    public GameObject enemyBulletPrefab;

    [Tooltip("开火间隔")]
    [Min(0.05f)] public float fireInterval = 1.8f;

    [Tooltip("处于该距离内才会开火")]
    [Min(0f)] public float shootRange = 9f;

    [Tooltip("子弹生成位置相对自身的偏移，避免贴脸生成")]
    [Min(0f)] public float muzzleOffset = 0.7f;

    float fireTimer;

    protected override void FixedUpdate()
    {
        if (enemyStats == null || target == null) return;

        Vector3 toTarget = target.position - transform.position;
        float distance = toTarget.magnitude;
        if (distance <= 0.001f) return;
        Vector3 dir = toTarget / distance;

        if (distance > preferredDistance + keepDistanceTolerance)
        {
            // 太远：靠近到理想射程
            transform.position += dir * enemyStats.moveSpeed * Time.deltaTime;
        }
        else if (distance < preferredDistance - keepDistanceTolerance)
        {
            // 太近：后退拉开距离
            transform.position -= dir * enemyStats.moveSpeed * Time.deltaTime;
        }
        // 处于死区内则原地不动，专心开火
    }

    protected override void Update()
    {
        base.Update();

        if (enemyStats == null || target == null || enemyBulletPrefab == null) return;

        fireTimer += Time.deltaTime;
        if (fireTimer < fireInterval) return;

        // 玩家跑出射程时不开火，但继续累计计时，回到射程后立即开一枪
        if (Vector2.Distance(transform.position, target.position) > shootRange) return;

        fireTimer = 0f;
        Shoot();
    }

    void Shoot()
    {
        Vector3 direction = (target.position - transform.position).normalized;
        Vector3 spawnPosition = transform.position + direction * muzzleOffset;
        int damage = Mathf.Max(1, Mathf.RoundToInt(enemyStats.attackPower));

        CreateManager.GetInstance().CreateBullet(enemyBulletPrefab.name, enemyBulletPrefab, spawnPosition, direction, (bullet) =>
        {
            // 让子弹朝向飞行方向
            bullet.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            EnemyBullet enemyBullet = bullet.GetComponent<EnemyBullet>();
            if (enemyBullet != null)
            {
                enemyBullet.attackPower = damage;
            }
        });
    }
}
