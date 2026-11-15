using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class Enemy : MonoBehaviour
{
    protected Animator anim;
    protected Rigidbody2D rb;
    protected SpriteRenderer sr;
    protected Coroutine flashRedCoroutine;

    protected Color _originalColor;

    protected Transform target;//要跟随的目标

    // 所有敌人共用一个玩家引用：原来每个实例 Start 都调用 GameObject.Find("Player")，怪物多时开销明显
    static Transform cachedPlayerTarget;
    static readonly WaitForSeconds FlashWait = new WaitForSeconds(0.15f);
    static readonly UnityAction<GameObject> EmptyCallback = _ => { };

    [HideInInspector]public Stats_Enemy enemyStats;
    [HideInInspector]public float currentHealth;
    [HideInInspector] public bool dropMoneyOnDeath = true;//本次死亡是否掉落金钱：被玩家击杀为 true，撞到玩家/波次清场为 false
    protected bool isDead = false;//是否已死亡（防止霰弹枪等多发子弹同一帧重复判定死亡、重复掉钱/自爆）

    bool facingRight = true;//当前朝向，仅在翻转时写 transform.localScale
    bool facingInitialized;

    protected virtual void Start()
    {
        anim = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        target = GetPlayerTarget();
        sr = GetComponentInChildren<SpriteRenderer>();
        _originalColor = sr.color;
    }

    /// <summary>
    /// 取玩家 Transform（带静态缓存，避免每个敌人都做一次全局查找）
    /// </summary>
    static Transform GetPlayerTarget()
    {
        if (cachedPlayerTarget == null)
        {
            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null) cachedPlayerTarget = playerObj.transform;
        }
        return cachedPlayerTarget;
    }

    public virtual void EnemyStatChoose(string enemyModeName)
    {
        var enemyMode = CharacterDataManager.Instance.GetCharacterDataByID(enemyModeName) as Stats_Enemy;
        if (enemyMode != null)
        {
            enemyStats = enemyMode;
            currentHealth = enemyStats.maxHealth;
            dropMoneyOnDeath = true;//从对象池取出重新投入战斗时，恢复为"被击杀会掉钱"的默认状态
            isDead = false;//从对象池取出时重置存活标记
        }
        else
        {
            Debug.LogError($"转换失败：StatID为{enemyMode.StatID}的SO文件不是Stat_Enemy类");
        }
    }

    protected virtual void FixedUpdate()
    {
        if (enemyStats != null)
        { ChaseTarget(); }
    }

    protected virtual void Update()
    {
        if (enemyStats != null)
        { Flip(); }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        
    }

    public virtual void Hit(float damage) 
    {
        if (isDead || enemyStats == null) return;//已死亡（可能已回池）时忽略后续命中，避免多发子弹重复结算

        currentHealth =Mathf.Clamp(currentHealth - damage, 0, enemyStats.maxHealth);

        //anim.SetTrigger("Trigger");
        if (currentHealth <= 0)
        {
            AudioManager.PlaySfx("enemy_die");
            Die();
            return;
        }
        AudioManager.PlaySfx("enemy_hurt");

        // 受击闪红：同一时间只保留一段，不再每次命中都 StopAllCoroutines + 新建协程。
        // （原写法在高射速/霰弹命中时每颗子弹都会产生一次协程分配，是主要的 GC 来源之一）
        if (flashRedCoroutine == null && gameObject.activeInHierarchy)
        {
            flashRedCoroutine = StartCoroutine(FlashRed());
        }
    }

    protected IEnumerator FlashRed()
    {
        sr.color = Color.red;
        yield return FlashWait;
        if (sr != null) sr.color = _originalColor;
        flashRedCoroutine = null;
    }

    public virtual void Die() //死亡后回收到池子里面
    {
        if (isDead) return;//同一帧被多颗子弹/多次清场重复调用时直接忽略，保证一次死亡只掉一次钱
        isDead = true;

        if (flashRedCoroutine != null) 
        {
            StopCoroutine(flashRedCoroutine);
            flashRedCoroutine = null;
        }
        sr.color = _originalColor;
        CreateManager.GetInstance().Create("EnemyDieEffect", "Prefab/Effect/EnemyDieEffect/EnemyDieEffect", transform.position, EmptyCallback);

        // 只有玩家击杀才有震屏+顿帧；波次清场（清怪、撞死）不掉钱也不抖屏，避免整屏乱晃
        if (dropMoneyOnDeath)
        {
            PlayerFollow.Shake(0.13f, 0.16f);
            HitStop.Play(0.035f);
        }

        PoolManager.GetInstance().PushObj(transform.name,this.gameObject);
        EventCenter.GetInstance().EventTrigger<Enemy>("EnemyDie",this);//触发事件
    }


    protected virtual void ChaseTarget() 
    {
        if (target == null || enemyStats == null) return;

        Vector3 direction = target.position - transform.position;
        float distance = direction.magnitude;
        if (distance < 0.0001f) return;
        direction /= distance;

        // 刚体移动走 MovePosition：原来直接改 transform 会让物理引擎每帧重新同步刚体，怪物多时开销明显
        Vector2 next = (Vector2)transform.position + (Vector2)direction * (enemyStats.moveSpeed * Time.fixedDeltaTime);
        if (rb != null) rb.MovePosition(next);
        else transform.position = next;
    }

    protected virtual void Flip() 
    {
        if (target == null) return;

        bool playerToTheRight = target.position.x > transform.position.x;
        if (facingInitialized && facingRight == playerToTheRight) return;//朝向没变就不写 transform，避免每帧刷新缩放

        facingInitialized = true;
        facingRight = playerToTheRight;
        Vector3 scale = transform.localScale;
        float absX = Mathf.Abs(scale.x);
        transform.localScale = new Vector3(playerToTheRight ? absX : -absX, scale.y, scale.z);
    }

    protected virtual void OnDisable()
    {
        // 回池时 Unity 会中止协程，这里同步清掉引用，避免下次受击误判"正在闪红"而不闪
        flashRedCoroutine = null;
        if (sr != null) sr.color = _originalColor;
    }
}
