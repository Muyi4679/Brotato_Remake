using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    protected Rigidbody2D rb;
    protected Collider2D col;

    public float lifeTime;//生命周期
    public int attackPower;//子弹的攻击力

    #region ----Unity Functions----
    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

        // 子弹只做匀速直线运动，不需要动力学求解。改成 Kinematic 后物理求解器不再处理它们，
        // 子弹数量多时能明显降低 Physics2D.Simulate 的耗时；velocity 对 Kinematic 刚体依旧生效。
        if (rb != null) rb.bodyType = RigidbodyType2D.Kinematic;
    }

    protected virtual void OnEnable()
    {

    }

    protected virtual void OnDisable()
    {

    }
    protected virtual void Update()
    {

    }

    protected virtual void FixedUpdate()
    {

    }

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {

    }

    protected virtual void OnTriggerExit2D(Collider2D collision)
    {

    }
    #endregion ----Unity Functions----
    protected virtual void PushThis()
    {
        PoolManager.GetInstance().PushObj(gameObject.name, gameObject);
    }

    protected virtual void AfterHit()
    {

    }

    protected virtual void Reset()
    {

    }
}
