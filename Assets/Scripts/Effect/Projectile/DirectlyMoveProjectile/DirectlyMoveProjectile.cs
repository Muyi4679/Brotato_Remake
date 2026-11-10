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

    Coroutine lifeTimeCoroutine;

    // 同一颗子弹命中过的敌人，避免穿透时对同一敌人重复结算伤害
    readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();

    protected override void Update()
    {
        base.Update();
        if (spinSpeed != 0f)
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        hitEnemies.Clear();
        //movEffect.SetActive(true);
        lifeTimeCoroutine = StartCoroutine(LifeTimeEnumerator());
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

                if (lifeTimeCoroutine != null)
                {
                    StopCoroutine(lifeTimeCoroutine);
                    lifeTimeCoroutine = null;
                }
                rb.velocity = Vector2.zero;
                PushThis();
            }
            else
            { Debug.LogError($"Bullet：{collision.name}的tag为Enemy但无挂载Enemy脚本，请重新配置！"); }
            //movEffect.SetActive(false);
            //afterHitEffect.SetActive(true);

        }
        #endregion ----WallCollide----

    }

    public virtual void GiveBulletSpeed(Vector2 moveDirection)
    {
        //Debug.Log(moveDirection);
        rb.velocity = new Vector2(moveSpeed * moveDirection.x, moveSpeed * moveDirection.y);

    }

    IEnumerator LifeTimeEnumerator()
    {
        yield return new WaitForSeconds(lifeTime);
        //movEffect.SetActive(false);
        rb.velocity = Vector2.zero;
        PushThis();
        lifeTimeCoroutine = null;
    }

    protected override void Reset()
    {
        //movEffect.SetActive(false);
        //afterHitEffect.SetActive(false);
        hitEnemies.Clear();

        if (lifeTimeCoroutine != null)
        {
            StopCoroutine(lifeTimeCoroutine);
            lifeTimeCoroutine = null;
        }
        transform.rotation = Quaternion.identity;//设置无旋转
        transform.position = Vector2.zero;
    }
}
