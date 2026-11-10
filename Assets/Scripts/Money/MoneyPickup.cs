using UnityEngine;

/// <summary>
/// 金钱拾取物：挂在每个金钱预制体上。
/// 玩家进入吸附范围后金钱向玩家飞去，进入拾取距离后被拾取：
/// 拾取时只广播 "OnMoneyCollected" 事件（携带本拾取物引用）并自行回收到对象池，
/// 加多少钱、文本怎么刷新全部由 MoneyManager 监听事件处理，本脚本不直接引用任何管理器。
/// 数值参数（价值、拾取距离、吸附距离、吸附速度）全部由 moneyStats（Stats_Money 配置资产）提供，
/// 不同金钱预制体引用不同 Stats_Money 资产即可做出多种掉落金钱。
/// </summary>
public class MoneyPickup : MonoBehaviour
{
    [Tooltip("金钱配置资产（价值与拾取/吸附参数），不同种类金钱引用不同 Stats_Money")]
    public Stats_Money moneyStats;

    [Tooltip("掉落权重：敌人死亡随机掉钱时，该金钱被选中的相对概率（值越大越常见，0 表示不会被随机掉落）")]
    [Min(0)] public int dropWeight = 1;

    private Transform player;
    private bool collected = false;

    private void OnEnable()
    {
        // 对象池复用时重置状态；玩家引用延迟到 Update 中查找（此时玩家可能尚未生成）
        collected = false;
        player = null;
    }

    private void Update()
    {
        if (collected) return;

        // 未配置 Stats_Money 的金钱无法工作
        if (moneyStats == null)
        {
            Debug.LogError($"MoneyPickup：{gameObject.name} 未配置 Stats_Money 资产，请在预制体上绑定！");
            return;
        }

        // 本地查找真正移动的玩家（Player 脚本所在物体），找到后缓存，引用失效时自动重查
        if (player == null)
        {
            Player playerScript = FindObjectOfType<Player>();
            if (playerScript != null) player = playerScript.transform;
        }
        if (player == null) return;

        float distance = Vector2.Distance(transform.position, player.position);

        if (distance <= moneyStats.pickupDistance)
        {
            Collect();
        }
        else if (distance <= moneyStats.magnetDistance)
        {
            // 吸附：朝玩家直线飞过去
            transform.position = Vector3.MoveTowards(transform.position, player.position, moneyStats.magnetSpeed * Time.deltaTime);
        }
    }

    // 拾取：广播拾取事件（由 MoneyManager 监听后加钱），随后回收到对象池
    private void Collect()
    {
        collected = true;
        AudioManager.PlaySfx("pickup");
        EventCenter.GetInstance().EventTrigger<MoneyPickup>("OnMoneyCollected", this);
        PoolManager.GetInstance().PushObj(gameObject.name, gameObject);
    }
}
