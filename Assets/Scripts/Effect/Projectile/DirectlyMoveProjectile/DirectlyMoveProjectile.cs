﻿using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DirectlyMoveProjectile : Projectile
{
    public float moveSpeed;

    [Tooltip("还能穿透的敌人数：0 表示命中第一个敌人就消失，>0 时命中后继续飞行")]
    [Min(0)] public int pierceCount = 0;

    [Tooltip("飞行时的自转速度（度/秒），0 表示不旋转；手里剑这类投掷武器用")]
    public float spinSpeed = 0f;

    [Tooltip("越出场地边界多远之后回收（世界单位）：子弹飞出地图一点点就归还对象池，不必等存活时间结束")]
    public float outOfBoundsMargin = 1.5f;

    // 场地边界只需要向 EnemyManager 取一次（它以 BorderPoints 为准），所有子弹共用
    static Rect cachedMapBounds;
    static bool hasMapBounds;

    // 用计时器代替协程：每次开火都 StartCoroutine 会持续产生托管分配，高射速时是主要的 GC 来源
    float lifeTimer;

    // 同一颗子弹命中过的敌人，避免穿透时对同一敌人重复结算伤害
    readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();

    protected override void Update()
    {
        base.Update();
        if (spinSpeed != 0f)
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        }

        if (lifeTimer > 0f)
        {
            lifeTimer -= Time.deltaTime;
            if (lifeTimer <= 0f)
            {
                Recycle();
                return;
            }
        }

        //飞出地图边缘一点点就回收，避免子弹在场地外一直飞、占着池对象
        if (IsOutOfMap()) Recycle();
    }

    bool IsOutOfMap()
    {
        if (!hasMapBounds)
        {
            EnemyManager manager = EnemyManager.Instance;
            if (manager == null) return false;//拿不到场地边界时交给存活时间回收
            cachedMapBounds = manager.GetMapBounds();
            hasMapBounds = true;
        }

        Vector2 pos = transform.position;
        return pos.x < cachedMapBounds.xMin - outOfBoundsMargin
            || pos.x > cachedMapBounds.xMax + outOfBoundsMargin
            || pos.y < cachedMapBounds.yMin - outOfBoundsMargin
            || pos.y > cachedMapBounds.yMax + outOfBoundsMargin;
    }

    void Recycle()
    {
        lifeTimer = 0f;
        rb.velocity = Vector2.zero;
        PushThis();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        hitEnemies.Clear();
        //movEffect.SetActive(true);
        lifeTimer = lifeTime;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        //Debug.Log("已调用");
        Reset();

    }
    protected override void OnTriggerEnter2D(Collider2D collision)
    {
        base.OnTriggerEnter2D(collision);
        #region ----WallCollide----
        if (collision.gameObject.tag == "Enemy")//造成伤害
        {
            Enemy enemyComponent;
            if (collision.TryGetComponent<Enemy>(out enemyComponent))
            {
                // 穿透时同一敌人只结算一次伤害
                if (hitEnemies.Contains(enemyComponent)) return;
                hitEnemies.Add(enemyComponent);

                enemyComponent.Hit(attackPower);

                // 还有穿透次数：继续飞行，不回收
                if (pierceCount > 0)
                {
                    pierceCount--;
                    return;
                }

                lifeTimer = 0f;
                rb.velocity = Vector2.zero;
                PushThis();
            }
            else
            { Debug.LogError($"Bullet：{collision.name}的tag为Enemy但无挂载Enemy脚本，请重新配置！"); }            //movEffect.SetActive(false);
            //afterHitEffect.SetActive(true);

        }
        #endregion ----WallCollide----

    }

    public virtual void GiveBulletSpeed(Vector2 moveDirection)
    {
        //Debug.Log(moveDirection);
        rb.velocity = new Vector2(moveSpeed * moveDirection.x, moveSpeed * moveDirection.y);

    }

    protected override void Reset()
    {
        //movEffect.SetActive(false);
        //afterHitEffect.SetActive(false);
        hitEnemies.Clear();
        lifeTimer = 0f;
        transform.rotation = Quaternion.identity;//设置无旋转
        transform.position = Vector2.zero;
    }
}
