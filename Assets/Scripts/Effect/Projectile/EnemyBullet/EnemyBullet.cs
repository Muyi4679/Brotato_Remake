using UnityEngine;

/// <summary>
/// 敌人专用子弹：只对玩家造成伤害，不会误伤敌人。
/// 与玩家子弹互不复用，避免伤害、穿透等参数互相污染。
/// </summary>
public class EnemyBullet : DirectlyMoveProjectile
{
    protected override void OnTriggerEnter2D(Collider2D collision)
    {
        // 只处理撞到玩家的情况，敌人子弹不与敌人发生交互
        Player player = collision.GetComponentInParent<Player>();
        if (player == null) return;

        player.Hit(attackPower);
        rb.velocity = Vector2.zero;
        PushThis();
    }
}
