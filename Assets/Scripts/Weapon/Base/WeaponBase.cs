using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public class WeaponBase : MonoBehaviour//武器基类，挂载到武器上（子类实现各自的攻击逻辑）
{
    //[SerializeField] GameObject muzzle;
    [SerializeField] protected Transform muzzlePosition;//枪口位置
    [SerializeField] protected float fireDistance;//索敌/攻击范围
    protected float closestDistance;//离武器最近的敌人的距离
    [SerializeField] protected float fireRate;//攻击频率
    protected float timeSinceLastShot;//距上次攻击的时间
    [SerializeField] protected GameObject bulletGameObject;//子弹游戏物体
    protected Vector2 direction;
    protected Enemy closestEnemy;

    // 索敌节流：目标每 0.1 秒重新搜索一次，避免每帧遍历全部敌人
    const float TargetSearchInterval = 0.1f;
    float findTargetTimer;
    float currentAimAngle;//当前已写入 transform 的朝向角度，角度变化很小时不再重复写入

    protected Animator anim;

    protected bool canMove;

    // 只读属性：供商店面板等外部系统读取武器数值，字段本身仍保持 protected 不被随意修改
    public float FireDistance => fireDistance;
    public float FireRate => fireRate;

    #region 档位（合成升级）
    [Header("档位（合成升级）")]
    [Tooltip("当前档位：0=I级，1=II级，2=III级，3=IV级（封顶）。两把同款同档可合成为高一档")]
    [SerializeField, Range(0, 3)] protected int tier = 0;
    [Tooltip("各档位对应的购买价格（与商店售价一致），长度固定 4。回收返还当前档位价格的 25%")]
    public int[] tierPrices = new int[4];

    public static readonly string[] TierNames = { "I", "II", "III", "IV" };
    public const int MaxTier = 3;

    // 档位配色（对齐原版《土豆兄弟》：I 白、II 蓝、III 紫、IV 红）。
    // 商店武器槽边框与武器详情面板的等级文字都用这套颜色，一眼就能看出武器档位。
    public static readonly Color[] TierColors =
    {
        new Color(0.88f, 0.90f, 0.93f, 1f), // I 白
        new Color(0.30f, 0.60f, 1.00f, 1f), // II 蓝
        new Color(0.72f, 0.42f, 0.98f, 1f), // III 紫
        new Color(0.95f, 0.30f, 0.28f, 1f), // IV 红
    };

    public static Color GetTierColor(int t)
    {
        return TierColors[Mathf.Clamp(t, 0, MaxTier)];
    }

    public int Tier => tier;
    public string TierName => TierNames[Mathf.Clamp(tier, 0, MaxTier)];

    // 当前档位的价格（用于回收折算）
    public int CurrentTierPrice
    {
        get
        {
            if (tierPrices == null || tierPrices.Length != 4) return 0;
            return tierPrices[Mathf.Clamp(tier, 0, MaxTier)];
        }
    }

    /// <summary>
    /// 指定档位的购买价格（商店按档位上架时用来定售价）。未配置档位价格时返回 0。
    /// </summary>
    public int GetTierPrice(int t)
    {
        if (tierPrices == null || tierPrices.Length != 4) return 0;
        return tierPrices[Mathf.Clamp(t, 0, MaxTier)];
    }

    // 回收返还金额 = 当前档位价格的 25%，向下取整，至少 1
    public int RecycleRefund => Mathf.Max(1, Mathf.FloorToInt(CurrentTierPrice * 0.25f));

    /// <summary>
    /// 设置档位并应用该档位的数值（合成升档、从对象池取出重置时调用）
    /// </summary>
    public void SetTier(int newTier)
    {
        tier = Mathf.Clamp(newTier, 0, MaxTier);
        ApplyTierStats();
    }

    /// <summary>
    /// 把当前档位的数值写入武器字段。子类按各自差异化维度（弹数/穿透/扇形等）覆写；
    /// 数组未配置（长度不为 4）时跳过对应字段，保持预制体上的原值。
    /// </summary>
    protected virtual void ApplyTierStats()
    {
    }
    #endregion

    #region 玩家属性加成（升级词条生效入口）
    Player cachedPlayer;
    protected Player CachedPlayer
    {
        get
        {
            if (cachedPlayer == null) cachedPlayer = FindObjectOfType<Player>();
            return cachedPlayer;
        }
    }

    // 玩家范围词条给本武器的加成：远程读"远程攻击范围"，近战在子类里改读"近战攻击范围"
    protected virtual float PlayerRangeBonus
    {
        get
        {
            var ps = CachedPlayer != null ? CachedPlayer.playerStats : null;
            return ps != null ? ps.range : 0f;
        }
    }

    // 实际索敌/攻击范围 = 武器自带射程 + 玩家范围词条加成
    protected float EffectiveFireDistance
    {
        get { return fireDistance + PlayerRangeBonus; }
    }

    // 实际攻击间隔 = 武器自带间隔 / (1 + 玩家 attackSpeed)（升级词条"反射"，0.1 = 攻速 +10%）
    protected float EffectiveFireRate
    {
        get
        {
            var ps = CachedPlayer != null ? CachedPlayer.playerStats : null;
            float mul = 1f + (ps != null ? ps.attackSpeed : 0f);
            return Mathf.Max(0.05f, fireRate / mul);
        }
    }

    // 伤害倍率 = 1 + 玩家 percentDamage（升级词条"三头肌"，近战远程通吃）
    protected float DamageMultiplier
    {
        get
        {
            var ps = CachedPlayer != null ? CachedPlayer.playerStats : null;
            return 1f + (ps != null ? ps.percentDamage : 0f);
        }
    }
    #endregion

    #region 编辑器可视化
    [Header("编辑器可视化")]
    [Tooltip("是否在 Scene 视图中绘制攻击范围圆圈")]
    [SerializeField] bool showRangeGizmo = true;
    [Tooltip("范围圆圈的分段数，越大越平滑")]
    [SerializeField, Range(16, 128)] int gizmoSegments = 64;

    static readonly Color GizmoNormalColor = new Color(1f, 0.85f, 0.2f, 0.45f);//未选中时的暗黄色
    static readonly Color GizmoSelectedColor = new Color(1f, 0.92f, 0.02f, 1f);//选中时的亮黄色
    const float CenterMarkSize = 0.15f;//圆心十字的半边长
    const float MuzzleMarkSize = 0.1f;//枪口标记的半边长

    // 未选中时也绘制（较暗），方便一眼看到所有武器的覆盖范围；需打开 Scene 视图的 Gizmos 开关
    protected virtual void OnDrawGizmos()
    {
        if (!showRangeGizmo || fireDistance <= 0f) return;
        Gizmos.color = GizmoNormalColor;
        DrawWireCircle(transform.position, fireDistance, gizmoSegments);
    }

    // 选中武器物体时高亮显示：亮黄圆圈 + 圆心十字 + 枪口标记
    protected virtual void OnDrawGizmosSelected()
    {
        if (!showRangeGizmo || fireDistance <= 0f) return;

        Vector3 center = transform.position;
        Gizmos.color = GizmoSelectedColor;
        DrawWireCircle(center, fireDistance, gizmoSegments);

        // 圆心十字标记
        Gizmos.DrawLine(center + Vector3.left * CenterMarkSize, center + Vector3.right * CenterMarkSize);
        Gizmos.DrawLine(center + Vector3.down * CenterMarkSize, center + Vector3.up * CenterMarkSize);

        // 枪口位置标记（小十字 + 与圆心的连线）
        if (muzzlePosition != null)
        {
            Vector3 muzzle = muzzlePosition.position;
            Gizmos.DrawLine(center, muzzle);
            Gizmos.DrawLine(muzzle + Vector3.left * MuzzleMarkSize, muzzle + Vector3.right * MuzzleMarkSize);
            Gizmos.DrawLine(muzzle + Vector3.down * MuzzleMarkSize, muzzle + Vector3.up * MuzzleMarkSize);
        }
    }

    /// <summary>
    /// 用多段线段在 X-Y 平面画一个圆圈（Gizmos 没有内置 2D 圆）
    /// </summary>
    protected static void DrawWireCircle(Vector3 center, float radius, int segments)
    {
        if (radius <= 0f || segments < 3) return;
        Vector3 prev = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * (Mathf.PI * 2f / segments);
            Vector3 curr = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            Gizmos.DrawLine(prev, curr);
            prev = curr;
        }
    }
    #endregion

    #region Enable
    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        //EventCenter.GetInstance().AddEventListener("OnWaveEnded", OnWaveEnded);
        EventCenter.GetInstance().AddEventListener<bool>("SetPlayerMove", SetCanMove);
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        //EventCenter.GetInstance().RemoveEventListener("OnWaveEnded", OnWaveEnded);
        EventCenter.GetInstance().RemoveEventListener<bool>("SetPlayerMove",SetCanMove);
    }
    #endregion

    protected void Start()
    {
        anim = GetComponent<Animator>();
    }

    protected void OnWaveStarted(Stats_Wave waveData)
    {
        closestDistance = fireDistance;
    }

    protected void OnWaveEnded()
    {

    }

    protected virtual void Update()
    {
        if (!LevelManager.Instance.IsWaveActive()) return;

        // 索敌降频：锁定目标每 0.1 秒刷新一次，瞄准仍逐帧跟随。
        // 原来每帧对全部存活敌人做一次距离遍历，武器多、敌人多时是主要的脚本开销。
        findTargetTimer -= Time.deltaTime;
        if (findTargetTimer <= 0f || closestEnemy == null
            || !closestEnemy.isActiveAndEnabled || closestEnemy.currentHealth <= 0f)
        {
            findTargetTimer = TargetSearchInterval;
            FindCloseEnemy();
        }

        AimToEnemy();
    }

    public void SetCanMove(bool canMove)
    {
        this.canMove = canMove;
    }

    protected virtual void FindCloseEnemy()//寻找攻击范围内的敌人
    {
        List<Enemy> activeEnemies = EnemyManager.Instance.GetActiveEnemies();

        // 每帧重新以射程为基准找最近敌人：
        // 若场上没有敌人 / 所有敌人都超出射程，则 closestEnemy 置空，武器停止开火。
        // 否则会出现“敌人走出射程后武器仍朝着原方向不断射击”的问题。
        closestEnemy = null;
        closestDistance = EffectiveFireDistance;
        float closestSqrDistance = closestDistance * closestDistance;

        foreach (Enemy enemy in activeEnemies)
        {
            if (enemy == null) continue;

            // 已被回收进对象池（未激活）或血量归零（已死亡但还没从存活列表移除）的敌人不再作为目标。
            // 敌人死亡后对象只是 SetActive(false) 回池，引用并不为 null；若不排除，
            // 武器会继续朝尸体所在位置开火，表现为"场上没敌人还在射击"。
            if (!enemy.isActiveAndEnabled) continue;
            if (enemy.currentHealth <= 0f) continue;

            float sqrDistance = ((Vector2)(enemy.transform.position - transform.position)).sqrMagnitude;
            if (sqrDistance < closestSqrDistance)
            {
                closestSqrDistance = sqrDistance;
                closestDistance = Mathf.Sqrt(sqrDistance);
                closestEnemy = enemy;
            }
        }
    }

    protected virtual void AimToEnemy() //武器朝向敌人
    {
        if (closestEnemy == null)
        {
            if (transform.rotation != Quaternion.identity)
            {
                transform.rotation = Quaternion.identity;
            }
            currentAimAngle = 0f;
            return;
        }

        direction = (closestEnemy.transform.position - transform.position).normalized;//朝向向量，并标准化

        float angle=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;//弧度转角度

        // 角度变化小于 0.2 度时不写 transform，避免每帧刷新所有武器的旋转
        if (Mathf.Abs(Mathf.DeltaAngle(currentAimAngle, angle)) < 0.2f) return;
        currentAimAngle = angle;
        transform.rotation= Quaternion.Euler(0,0,angle);
    }


}
