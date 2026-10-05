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

    protected Animator anim;

    protected bool canMove;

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
        if (LevelManager.Instance.IsWaveActive())
        {
            FindCloseEnemy();
            AimToEnemy();

        }

    }

    public void SetCanMove(bool canMove)
    {
        this.canMove = canMove;
    }

    protected virtual void FindCloseEnemy()//寻找攻击范围内的敌人
    {
        List<Enemy> activeEnemies = EnemyManager.Instance.GetActiveEnemies();
        if (closestEnemy != null && !activeEnemies.Contains(closestEnemy))
        {
            closestEnemy = null;
        }
        foreach (Enemy enemy in activeEnemies)
        {
            float distance = Vector2.Distance(transform.position,enemy.transform.position);
            if (distance < closestDistance)
            {
                closestEnemy = enemy;
            }
        }
    }

    protected virtual void AimToEnemy() //武器朝向敌人
    {
        if (closestEnemy == null && transform.rotation == Quaternion.identity)
        { return; }
        else if (closestEnemy == null && transform.rotation != Quaternion.identity)
        {
            transform.rotation = Quaternion.identity;
            return;
        }
        //Debug.Log(closestEnemy);
        direction = (closestEnemy.transform.position - transform.position).normalized;//朝向向量，并标准化

        float angle=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;//弧度转角度
        transform.rotation= Quaternion.Euler(0,0,angle);
    }


}
