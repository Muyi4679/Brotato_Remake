using UnityEngine;

/// <summary>
/// 冲锋兵：靠近玩家后先原地蓄力（闪红警示），随后沿锁定方向高速冲刺，
/// 冲刺结束停顿片刻再进入下一轮。作用是逼迫玩家侧向走位躲闪。
/// </summary>
public class Enemy_Charger : Enemy
{
    [Header("冲锋参数")]
    [Tooltip("进入蓄力状态的距离：玩家进入该范围才开始蓄力")]
    [Min(0f)] public float triggerDistance = 8f;

    [Tooltip("蓄力（前摇）时间，期间原地不动并闪红警示")]
    [Min(0f)] public float windUpTime = 0.5f;

    [Tooltip("冲刺速度")]
    [Min(0f)] public float dashSpeed = 12f;

    [Tooltip("冲刺持续时间")]
    [Min(0f)] public float dashDuration = 0.45f;

    [Tooltip("冲刺结束后的停顿时间，给玩家输出/躲避的窗口")]
    [Min(0f)] public float recoverTime = 0.5f;

    [Tooltip("蓄力时的警示颜色")]
    public Color windUpColor = new Color(1f, 0.3f, 0.3f, 1f);

    // 冲锋状态：追人 -> 蓄力 -> 冲刺 -> 停顿
    enum State { Chase, WindUp, Dash, Recover }

    State state = State.Chase;
    float stateTimer;
    Vector3 dashDirection = Vector3.right;

    protected override void FixedUpdate()
    {
        if (enemyStats == null || target == null) return;

        switch (state)
        {
            case State.Chase:
                base.ChaseTarget();
                if (Vector2.Distance(transform.position, target.position) <= triggerDistance)
                {
                    state = State.WindUp;
                    stateTimer = 0f;
                    // 蓄力瞬间锁定方向，之后玩家移动也不会改变冲刺方向
                    dashDirection = (target.position - transform.position).normalized;
                }
                break;

            case State.WindUp:
                stateTimer += Time.deltaTime;
                // 在原始颜色与警示色之间来回插值，做出闪烁预警
                if (sr != null)
                {
                    float t = Mathf.PingPong(stateTimer / Mathf.Max(0.01f, windUpTime), 1f);
                    sr.color = Color.Lerp(_originalColor, windUpColor, t);
                }
                if (stateTimer >= windUpTime)
                {
                    if (sr != null) sr.color = _originalColor;
                    state = State.Dash;
                    stateTimer = 0f;
                }
                break;

            case State.Dash:
                transform.position += dashDirection * dashSpeed * Time.deltaTime;
                stateTimer += Time.deltaTime;
                if (stateTimer >= dashDuration)
                {
                    state = State.Recover;
                    stateTimer = 0f;
                }
                break;

            case State.Recover:
                stateTimer += Time.deltaTime;
                if (stateTimer >= recoverTime)
                {
                    state = State.Chase;
                }
                break;
        }
    }
}
