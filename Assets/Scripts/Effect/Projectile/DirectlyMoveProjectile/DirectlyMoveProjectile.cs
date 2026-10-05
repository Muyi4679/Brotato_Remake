using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DirectlyMoveProjectile : Projectile
{
    public float moveSpeed;
    Coroutine lifeTimeCoroutine;

    protected override void OnEnable()
    {
        base.OnEnable();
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
            if (lifeTimeCoroutine != null)
            {
                StopCoroutine(lifeTimeCoroutine);
                lifeTimeCoroutine = null;
            }
            rb.velocity = Vector2.zero;
            Enemy enemyComponent;
            if (collision.TryGetComponent<Enemy>(out enemyComponent))
            {
                enemyComponent.Hit(attackPower);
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

        if (lifeTimeCoroutine != null)
        {
            StopCoroutine(lifeTimeCoroutine);
            lifeTimeCoroutine = null;
        }
        transform.rotation = Quaternion.identity;//设置无旋转
        transform.position = Vector2.zero;
    }
}
