using UnityEngine;

/// <summary>
/// 自爆兵：被玩家武器击杀时自爆，对爆炸半径内的玩家造成伤害。
/// 撞到玩家被"接触击杀"时不重复爆炸（接触伤害已由 Player 结算）。
/// </summary>
public class Enemy_Bomber : Enemy
{
    [Header("自爆参数")]
    [Tooltip("爆炸半径：玩家在该范围内才会受到爆炸伤害")]
    [Min(0f)] public float explodeRadius = 2.2f;

    [Tooltip("爆炸对玩家造成的伤害")]
    [Min(0)] public int explodeDamage = 8;

    public override void Die()
    {
        if (isDead) return;//已死亡时直接返回，避免同一帧重复自爆

        // dropMoneyOnDeath 为 true 表示本次是被玩家武器击杀，此时触发自爆；
        // 撞到玩家时 Player 会先把它置为 false，接触伤害已经结算过，不再重复爆炸
        if (dropMoneyOnDeath)
        {
            Explode();
        }
        base.Die();
    }

    void Explode()
    {
        AudioManager.PlaySfx("explosion");
        Player player = FindObjectOfType<Player>();
        if (player == null) return;

        if (Vector2.Distance(player.transform.position, transform.position) <= explodeRadius)
        {
            player.Hit(explodeDamage);
        }
    }
}
