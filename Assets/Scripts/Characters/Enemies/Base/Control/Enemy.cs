using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    protected Animator anim;
    protected Rigidbody2D rb;
    protected SpriteRenderer sr;
    protected Coroutine flashRedCoroutine;

    protected Color _originalColor;

    protected Transform target;//要跟随的目标

    [HideInInspector]public Stats_Enemy enemyStats;
    [HideInInspector]public float currentHealth;
    [HideInInspector] public bool dropMoneyOnDeath = true;//本次死亡是否掉落金钱：被玩家击杀为 true，撞到玩家/波次清场为 false
    protected bool isDead = false;//是否已死亡（防止霰弹枪等多发子弹同一帧重复判定死亡、重复掉钱/自爆）

    protected virtual void Start()
    {
        anim = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        target = GameObject.Find("Player").transform;
        sr = GetComponentInChildren<SpriteRenderer>();
        _originalColor = sr.color;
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
        StopAllCoroutines();
        if (gameObject.activeInHierarchy) 
        {
            flashRedCoroutine = StartCoroutine(FlashRed());
        }
        
    }

    protected IEnumerator FlashRed()
    {
        float flashTime = 0.15f;
        sr.color = Color.red;
        yield return new WaitForSeconds(flashTime);
        sr.color = _originalColor;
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
        CreateManager.GetInstance().Create("EnemyDieEffect", "Prefab/Effect/EnemyDieEffect/EnemyDieEffect", transform.position, (obj) => { });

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
        if (target != null)
        {
            Vector3 direction = target.position - transform.position;
            direction.Normalize();
            { transform.position += direction * enemyStats.moveSpeed * Time.deltaTime; }
        }
    }

    protected virtual void Flip() 
    {
        var playerToTheRight=target.position.x>transform.position.x;
        transform.localScale = new Vector2(playerToTheRight ? 1:-1 , 1);
    }
}
