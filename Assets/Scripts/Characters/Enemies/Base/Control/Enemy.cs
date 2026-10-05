using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using static UnityEditor.FilePathAttribute;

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
        currentHealth =Mathf.Clamp(currentHealth - damage, 0, enemyStats.maxHealth);
        //anim.SetTrigger("Trigger");
        if (currentHealth <= 0)
        { Die(); }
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
        if (flashRedCoroutine != null) 
        {
            StopCoroutine(flashRedCoroutine);
            flashRedCoroutine = null;
        }
        sr.color = _originalColor;
        CreateManager.GetInstance().Create("EnemyDieEffect", "Prefab/Effect/EnemyDieEffect/EnemyDieEffect", transform.position, (obj) => { });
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
