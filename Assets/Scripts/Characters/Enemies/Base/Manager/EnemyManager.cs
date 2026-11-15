using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;
using static UnityEngine.EventSystems.EventTrigger;

public class EnemyManager : MonoBaseManager<EnemyManager>//负责与LevelManager联动进行刷怪
{
    [HideInInspector]public static LevelManager levelManager;

    [Tooltip("是否禁用敌人生成（编辑器测试用）")]
    public bool disableSpawn = false;

    public List<Stats_Enemy> currentWaveEnemyPool =new List<Stats_Enemy>();//本波要刷出的怪物，每次波次重置
    //key=敌人类型名，value=Stats_Enemy数据
    public Dictionary<string, Stats_Enemy> currentWaveEnemyDic =new Dictionary<string, Stats_Enemy>();

    [SerializeField] GameObject spawnMark;//生成敌人前的预警标记
    [SerializeField]float shineTime;
    [SerializeField, Tooltip("不生成怪物的半径：Player 周围该圆形范围内不会刷新怪物")]
    float minSpawnDistanceFromPlayer = 5f;//玩家周围不刷怪的圆形范围半径
    [SerializeField, Tooltip("刷怪范围：以场地中心为原点，水平方向的半宽（需随地图缩放同步调整）")]
    float spawnAreaHalfWidth = 16f;
    [SerializeField, Tooltip("刷怪范围：以场地中心为原点，垂直方向的半高（需随地图缩放同步调整）")]
    float spawnAreaHalfHeight = 17f;
    [SerializeField, Tooltip("刷怪范围参考点：取其所有子物体的位置作为刷怪矩形边界；留空则使用上面的半宽/半高")]
    Transform spawnAreaPoints;
    [HideInInspector] public Transform enemyParent;//enemy的父物体

    [SerializeField] List<Enemy> activeEnemies;//场上还存活的敌人
    private float spawnTimer;//刷怪间隔计时

    [Header("对象池预热（降低战斗中实时生成的开销）")]
    [Tooltip("波次开始时按同屏上限预先创建敌人实例，避免刷怪高峰临时 Instantiate 造成卡顿")]
    public bool prewarmEnemyPool = true;
    [Tooltip("预热时每帧最多创建多少个实例，越小越平滑")]
    public int prewarmPerFrame = 5;

    Coroutine prewarmCoroutine;//正在进行的预热协程

    // 正在等待 shineTime 结束的预警协程 / 预警标记：
    // 波次在等待期间结束时，需要停止这些协程并回收标记，避免波次结束后还生成敌人。
    readonly List<Coroutine> pendingSpawnCoroutines = new List<Coroutine>();
    readonly List<GameObject> pendingSpawnMarks = new List<GameObject>();

    Transform playerTransform;//实际移动的玩家 Transform（Player 组件所在物体，缓存用）

    // 复用列表：原来每次刷怪都新建一个 List 筛选普通敌人/可刷敌人，怪多时会产生大量小对象
    readonly List<Stats_Enemy> normalEnemyCache = new List<Stats_Enemy>();
    List<Stats_Enemy> normalEnemyCacheSource;
    readonly List<Stats_Enemy> availableEnemyCache = new List<Stats_Enemy>();

    //游戏失败后停止刷怪标志
    private bool isGameFailed = false;

    private void Start()
    {
        Initialize();
    }

    private void Update()
    {
        SpawnUpdate();
    }

    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveStarted",OnWaveStarted);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
        EventCenter.GetInstance().AddEventListener("GameFailed",TriggerGameFailed);
        EventCenter.GetInstance().AddEventListener<Enemy>("EnemyDie", OnEnemyDie);
        EventCenter.GetInstance().AddEventListener("OnGameReset", OnGameReset);
        EventCenter.GetInstance().AddEventListener("OnLevelCompleted",OnLevelCompleted);
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveStarted",OnWaveStarted);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
        EventCenter.GetInstance().RemoveEventListener("GameFailed", TriggerGameFailed);
        EventCenter.GetInstance().RemoveEventListener<Enemy>("EnemyDie", OnEnemyDie);
        EventCenter.GetInstance().RemoveEventListener("OnGameReset",OnGameReset);
        EventCenter.GetInstance().RemoveEventListener("OnLevelCompleted", OnLevelCompleted);
    }

    #region 初始化
    private void Initialize()
    {
        currentWaveEnemyPool.Clear();
        currentWaveEnemyDic.Clear();
        enemyParent = GameObject.Find("Enemies").transform;
        levelManager = LevelManager.Instance;
        if (levelManager == null)
        {
            Debug.LogError("EnemyManager:未找到LevelManager的单例，请确认场景中有挂载");
            enabled = false;//停止执行本脚本，包括Update/LateUpdate、事件回调、协程等工作
            return;
        }

        activeEnemies = new List<Enemy>();


    }

    #endregion

    #region 波次处理
    void OnWaveStarted(Stats_Wave waveStat)
    {
        // 失败状态下不作处理
        if (isGameFailed) return;

        //重置刷怪计时器和存活敌人列表
        spawnTimer = 0;
        activeEnemies.Clear();

        //重新读取当前波次的怪物池数据,深拷贝，避免修改原值
        currentWaveEnemyPool = DeepCopyCurrentEnemyPool(waveStat.enemyPool);

        // 3. Boss波处理（是Boss波时使用当前波次的Boss配置）
        if (levelManager.IsBossWave())
        {
            SpawnBoss();
        }

        // 波次开始就把对象池按上限预热好，战斗中只从池里取，不再临时实例化
        StartPrewarmEnemyPool();
    }

    void OnWaveEnded(Stats_Wave waveStat)
    {
        if (isGameFailed) return;
        StopPrewarmEnemyPool();
        ClearAllEnemies();

    }

    #region 对象池预热
    void StartPrewarmEnemyPool()
    {
        StopPrewarmEnemyPool();
        if (!prewarmEnemyPool) return;
        prewarmCoroutine = StartCoroutine(PrewarmEnemyPoolCoroutine());
    }

    void StopPrewarmEnemyPool()
    {
        if (prewarmCoroutine != null)
        {
            StopCoroutine(prewarmCoroutine);
            prewarmCoroutine = null;
        }
    }

    /// <summary>
    /// 按"本波同屏上限 × 各敌人权重"预创建实例并压入对象池，每帧限量创建避免掉帧。
    /// </summary>
    IEnumerator PrewarmEnemyPoolCoroutine()
    {
        int target = levelManager.GetCurrentMaxEnemies();
        if (target <= 0)
        {
            prewarmCoroutine = null;
            yield break;
        }

        // 只预热普通敌人（Boss 单独生成）
        List<Stats_Enemy> normals = new List<Stats_Enemy>();
        int totalWeight = 0;
        foreach (Stats_Enemy enemy in currentWaveEnemyPool)
        {
            if (enemy == null || enemy.enemyType != EnemyType.Normal || enemy.enemyGameObject == null) continue;

            normals.Add(enemy);
            totalWeight += Mathf.Max(0, enemy.weight);
        }

        if (normals.Count == 0 || totalWeight <= 0)
        {
            prewarmCoroutine = null;
            yield break;
        }

        int createdThisFrame = 0;
        int perFrame = Mathf.Max(1, prewarmPerFrame);

        foreach (Stats_Enemy enemy in normals)
        {
            // 按权重分摊同屏上限，同时受该敌人类型自己的上限约束
            int share = Mathf.RoundToInt(target * (float)Mathf.Max(0, enemy.weight) / totalWeight);
            share = Mathf.Clamp(share, 0, levelManager.GetEnemyTypeMaxCount(enemy));

            int need = share - PoolManager.GetInstance().GetCachedCount(enemy.enemyID);
            for (int i = 0; i < need; i++)
            {
                PoolManager.GetInstance().CreateToPool(enemy.enemyGameObject, enemy.enemyID);

                createdThisFrame++;
                if (createdThisFrame >= perFrame)
                {
                    createdThisFrame = 0;
                    yield return null;
                }
            }
        }

        prewarmCoroutine = null;
    }
    #endregion


    /// <summary>
    /// 深拷贝怪物池，避免修改SO文件中的spawnedCount数据
    /// </summary>
    /// <param name="currentPoolData">本波怪物信息</param>
    private List<Stats_Enemy> DeepCopyCurrentEnemyPool(List<Stats_Enemy> originalPool)
    {
        //print(originalPool.Count);
        List<Stats_Enemy> newPool = new List<Stats_Enemy>();
        if (originalPool == null) return newPool;
        foreach (var original in originalPool)
        {
            if (original == null)
            {
                Debug.LogWarning("EnemyManager:检测到空的Stats_Enemy实例");
                continue;
            }

            // 再次重置此SO实例的数据，防止原实例残留上次的spawnedCount
            original.spawnedCount = 0;
            newPool.Add(original);

        }

        return newPool;
    }
    #endregion

    #region 刷怪
    private void SpawnUpdate()
    {
        //失败/胜利/波次未开始 => 不刷怪
        if (isGameFailed || disableSpawn || !levelManager.IsWaveActive()) return;

        float spawnInterval = levelManager.GetCurrentSpawnInterval();
        spawnTimer += Time.deltaTime;

        //检查怪物池是否有效
        if (currentWaveEnemyPool == null || currentWaveEnemyPool.Count == 0)
        {
            Debug.LogWarning($"EnemyManager:当前波次无可用的怪物池，请检查配置");
            return;
        }

        // 达到刷怪间隔且未达到当前波次的最大敌人上限
        if (spawnTimer >= spawnInterval && activeEnemies.Count < levelManager.GetCurrentMaxEnemies())
        {
            int spawnCountPerTick = levelManager.GetCurrentSpawnCountPerTick();
            for (int i = 0; i < spawnCountPerTick; i++)
            {
                if (activeEnemies.Count >= levelManager.GetCurrentMaxEnemies())
                    break;
                SpawnNormalEnemy(); //生成当前波次的敌人
            }
            spawnTimer = 0;
        }
    }

    /// <summary>
    /// 取出本波普通敌人列表（按怪物池引用缓存，只在波次切换时重建一次）
    /// </summary>
    List<Stats_Enemy> GetNormalEnemyCache()
    {
        if (!ReferenceEquals(normalEnemyCacheSource, currentWaveEnemyPool))
        {
            normalEnemyCacheSource = currentWaveEnemyPool;
            normalEnemyCache.Clear();
            if (currentWaveEnemyPool != null)
            {
                foreach (var enemy in currentWaveEnemyPool)
                {
                    if (enemy != null && enemy.enemyType == EnemyType.Normal)
                        normalEnemyCache.Add(enemy);
                }
            }
        }
        return normalEnemyCache;
    }

    void SpawnNormalEnemy()
    {
        List<Stats_Enemy> normalEnemyPool = GetNormalEnemyCache();
        if (normalEnemyPool.Count == 0)
        {
            Debug.LogWarning($"EnemyManager:当前波次没有普通敌人，请检查配置");
            return;
        }
        //从当前波次的敌人池中按权重选取
        Stats_Enemy spawnedEnemy = SelectEnemyByWeight(normalEnemyPool);
        if (spawnedEnemy!=null)
        {
            Vector2 spawnPosition = SelectRandomSpawnPosition();
            SetSpawnMark(shineTime, spawnPosition, spawnMark, () =>
            {
                InstanciateEnemy(spawnedEnemy, spawnPosition);
            });
        }

    }

    void SpawnBoss()
    {

    }

    /// <summary>
    /// 获取刷怪矩形的左下/右上边界：优先取参考点（如 BorderPoints）所有子物体的位置，
    /// 没有参考点时回退到以场地中心为原点的半宽/半高。
    /// </summary>
    /// <summary>
    /// 场地边界（世界坐标矩形），供子弹等需要判断越界回收的对象使用
    /// </summary>
    public Rect GetMapBounds()
    {
        GetSpawnBounds(out Vector2 min, out Vector2 max);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    void GetSpawnBounds(out Vector2 min, out Vector2 max)
    {
        min = new Vector2(-spawnAreaHalfWidth, -spawnAreaHalfHeight);
        max = new Vector2(spawnAreaHalfWidth, spawnAreaHalfHeight);

        if (spawnAreaPoints == null || spawnAreaPoints.childCount == 0) return;

        bool first = true;
        for (int i = 0; i < spawnAreaPoints.childCount; i++)
        {
            Vector2 pos = spawnAreaPoints.GetChild(i).position;
            if (first)
            {
                min = pos;
                max = pos;
                first = false;
            }
            else
            {
                min = Vector2.Min(min, pos);
                max = Vector2.Max(max, pos);
            }
        }
    }

    Vector2 SelectRandomSpawnPosition()
    {
        // 实际移动的是挂 Player 组件的子物体（根物体 PlayerObj 虽带 Player 标签但始终在原点）
        Transform playerT = GetPlayerTransform();
        Vector2 min, max;
        GetSpawnBounds(out min, out max);

        const int maxAttempts = 20;//最多重试次数，防止死循环
        for (int i = 0; i < maxAttempts; i++)
        {
            Vector2 pos = new Vector2(Random.Range(min.x, max.x),Random.Range(min.y, max.y));
            //没有玩家引用时不做距离限制
            if (playerT == null || Vector2.Distance(pos, playerT.position) >= minSpawnDistanceFromPlayer)
            {
                return pos;
            }
        }

        //重试用尽仍落在排除区内：把点沿远离玩家的方向推到半径边界之外
        Vector2 fallback = new Vector2(Random.Range(min.x, max.x),Random.Range(min.y, max.y));
        if (playerT != null)
        {
            Vector2 dir = (fallback - (Vector2)playerT.position).normalized;//远离玩家的方向
            if (dir == Vector2.zero) dir = Vector2.right;
            fallback = (Vector2)playerT.position + dir * (minSpawnDistanceFromPlayer + 0.5f);
            fallback.x = Mathf.Clamp(fallback.x, min.x, max.x);//保持在刷怪矩形范围内
            fallback.y = Mathf.Clamp(fallback.y, min.y, max.y);
        }
        return fallback;
    }

    /// <summary>
    /// 获取实际移动的玩家 Transform：Player 脚本挂在根物体 PlayerObj 的子物体 Player 上，
    /// 真正随 Rigidbody2D 移动的是该子物体，不能按 Player 标签找根物体（根物体始终停在原点）。
    /// 结果缓存，引用丢失（场景切换/物体销毁）时自动重新查找。
    /// </summary>
    Transform GetPlayerTransform()
    {
        if (playerTransform == null)
        {
            Player player = FindObjectOfType<Player>();
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }
        return playerTransform;
    }

    void SetSpawnMark(float shineTime,Vector2 position,GameObject gameObject,UnityAction callBack) //刷新前的提示标记
    {
        if (spawnMark == null)
        {
            Debug.LogError("EnemyManager:spawnMark为空，请检查设置");
            return;
        }
        PoolManager.GetInstance().GetObj(gameObject, (obj) =>
        {
            // 实例化出来的克隆体名字带 "(Clone)"，回收时按 mark.name 入池会变成另一个抽屉，
            // 导致刷怪标记永远命中不了池、每次刷怪都重新实例化。这里统一改回预制体名。
            obj.name = gameObject.name;
            obj.transform.position = position;
            PushShineMark(shineTime, obj, callBack);
        });
    }

    void PushShineMark(float shineTime,GameObject mark,UnityAction callBack)
    {
        // 波次未开始/已结束/已失败：不再生成敌人，直接回收预警标记
        if (LevelManager.Instance == null || !LevelManager.Instance.IsWaveActive() || isGameFailed)
        {
            if (mark != null) PoolManager.GetInstance().PushObj(mark.name, mark);
            return;
        }
        pendingSpawnMarks.Add(mark);
        Coroutine c = StartCoroutine(PushShineMarkCoroutine(shineTime, mark, callBack));
        pendingSpawnCoroutines.Add(c);
    }

    IEnumerator PushShineMarkCoroutine(float shineTime, GameObject mark, UnityAction callBack)
    {
        yield return new WaitForSeconds(shineTime);

        // 等待结束后先把自己从待处理列表移除，并回收预警标记
        pendingSpawnMarks.Remove(mark);
        if (mark != null)
        {
            PoolManager.GetInstance().PushObj(mark.name, mark);
        }

        // 等待期间波次可能已结束或游戏失败：此时不再生成敌人
        if (LevelManager.Instance == null || !LevelManager.Instance.IsWaveActive() || isGameFailed)
        {
            yield break;
        }

        callBack?.Invoke();
    }

    Stats_Enemy SelectEnemyByWeight(List<Stats_Enemy> currentPool) //按权重选取要刷的怪物
    {
        if (isGameFailed || currentPool == null) return null;
        //选取未达到数量上限的敌人（复用列表，避免每次刷怪都分配）
        List<Stats_Enemy> availableEnemies = availableEnemyCache;
        availableEnemies.Clear();
        int totalWeight = 0;
        foreach (Stats_Enemy enemy in currentPool )
        {
            // 同屏上限按 LevelManager 的全局倍率放大，否则类型上限会卡住整体刷怪压力
            if (enemy.spawnedCount < levelManager.GetEnemyTypeMaxCount(enemy))
            {
                availableEnemies.Add(enemy);
                totalWeight += enemy.weight;

            }
        }

        if (availableEnemies.Count == 0) return null;
        int randomWeight = Random.Range(0, totalWeight);
        int currentWeight = 0;
        foreach (var enemy in availableEnemies)
        {
            currentWeight += enemy.weight;
            if (randomWeight < currentWeight)
            {
                enemy.spawnedCount++; // 仅修改当前波次的计数
                return enemy;
            }
        }
        return availableEnemies[0];
    }

    void InstanciateEnemy(Stats_Enemy enemyData,Vector2 position)
    {
        //Debug.Log(enemyData);
        GameObject enemyGameObject = enemyData.enemyGameObject;
        if (enemyGameObject == null)
        {
            Debug.LogError($"{enemyData.name}的enemyGameObject为空，请检查设置");
            return;
        }
        // 真正生成前再校验一次波次状态：PoolManager.GetObj 的回调可能延迟一帧执行，
        // 期间波次可能已结束，此时不再生成敌人并把对象退回对象池。
        UnityAction<GameObject> finishSpawn = (obj) =>
        {
            if (levelManager == null || !levelManager.IsWaveActive() || isGameFailed)
            {
                PoolManager.GetInstance().PushObj(obj.name, obj);
                return;
            }
            Enemy enemyComponent;
            if (obj.TryGetComponent<Enemy>(out enemyComponent))
            {
                obj.transform.parent = enemyParent;
                enemyComponent.EnemyStatChoose(enemyData.StatID);
                obj.name = enemyData.enemyID;
                obj.transform.position = position;
                activeEnemies.Add(enemyComponent);
            }
            else
            {
                Debug.LogError($"无法从StatID为{enemyData.StatID}的物体上获取到Enemy组件，请检查配置!");
                PoolManager.GetInstance().PushObj(obj.name, obj);
            }
        };

        //从PoolManager池取实例，注意StatID是否同
        if (PoolManager.GetInstance().CheckObj(enemyData.enemyID))
        {
            PoolManager.GetInstance().GetObj(enemyData.enemyID, finishSpawn);
        }
        else
        {
            PoolManager.GetInstance().GetObj(enemyGameObject, finishSpawn);
        }
    }
    #endregion

    #region 敌人管理
    public void ClearAllEnemies() //波次结束时，清空所有的存活敌人
    {
        // 先停止所有未完成的生成预警协程，避免协程结束后又往 activeEnemies 里塞新敌人
        foreach (var co in pendingSpawnCoroutines)
        {
            if (co != null) StopCoroutine(co);
        }
        pendingSpawnCoroutines.Clear();

        // 回收还没结算的预警标记
        foreach (var mark in pendingSpawnMarks)
        {
            if (mark != null) PoolManager.GetInstance().PushObj(mark.name, mark);
        }
        pendingSpawnMarks.Clear();

        List<Enemy> enemiesToClear= new List<Enemy>(activeEnemies);
        foreach (Enemy enemy in enemiesToClear)
        {
            if (enemy == null) continue;
            //波次清场不属于被玩家击杀，不触发金钱掉落
            enemy.dropMoneyOnDeath = false;
            enemy.Die();
        }
        activeEnemies.Clear();
    }

    void OnEnemyDie(Enemy enemy)
    {
        if (isGameFailed) return;
        if (activeEnemies.Contains(enemy))
        {
            activeEnemies.Remove(enemy);

            // 敌人死亡时递减对应类型的 spawnedCount
            // 使 maxCountPerWave 表示"同屏最大存活数量"而非"累计生成上限"
            // 否则当累计生成数量达到 maxCountPerWave 后，波次剩余时间将不再生成敌人
            if (enemy.enemyStats != null && currentWaveEnemyPool != null)
            {
                string statID = enemy.enemyStats.StatID;
                foreach (var levelEnemy in currentWaveEnemyPool)
                {
                    if (levelEnemy != null && levelEnemy.StatID == statID)
                    {
                        levelEnemy.spawnedCount = Mathf.Max(0, levelEnemy.spawnedCount - 1);
                        break;
                    }
                }
            }

            // 金钱掉落不由战斗系统处理：MoneyManager 自行监听 "EnemyDie" 广播，
            // 根据 enemy.dropMoneyOnDeath 与敌人的掉落配置决定是否掉钱。
        }

    }

    public int GetActiveEnemyCount() => activeEnemies.Count;

    #endregion

    #region 失败,通关回调逻辑
    void TriggerGameFailed()
    {
        if (isGameFailed) return;
        isGameFailed = true;
        spawnTimer = 0;
        ClearAllEnemies();
        //Debug.Log($"EnemyManager:游戏失败，第 {levelManager.GetCurrentWaveNumber()} 波停止刷怪");
    }

    void OnGameReset()
    {
        isGameFailed = false;
        spawnTimer = 0;
        currentWaveEnemyPool.Clear();
        //Debug.Log("EnemyManager:游戏重置，恢复刷怪状态");
    }

    /// <summary>
    /// 重开当前波前的准备（结算面板"重新开始 / 重试"用）：
    /// 清除失败标记并清场，让随后触发的 OnWaveStarted 能正常重新刷怪。
    /// 与 OnGameReset 不同，不清空波次怪物池、不影响金钱/经验等局内进度。
    /// </summary>
    public void PrepareForRestart()
    {
        StopPrewarmEnemyPool();
        isGameFailed = false;
        spawnTimer = 0;
        ClearAllEnemies();
    }

    void OnLevelCompleted()
    {
        ClearAllEnemies();
    }

    public bool IsGameFailed() => isGameFailed;
    #endregion

    #region 对外提供的接口
    public List<Enemy> GetActiveEnemies() => activeEnemies;


    #endregion

    #region 编辑器可视化
    // 在 Scene 视图中画出 Player 周围不刷怪的圆形排除区（编辑模式和运行时都可视，圆心实时跟随移动的 Player）
    private void OnDrawGizmos()
    {
        // 刷怪矩形：优先按 BorderPoints 的标记点计算，方便直接对照边界调整参考点
        Vector2 min, max;
        GetSpawnBounds(out min, out max);
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.9f);//橙色
        Vector3 rectCenter = new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f);
        Vector3 rectSize = new Vector3(max.x - min.x, max.y - min.y, 0f);
        Gizmos.DrawWireCube(rectCenter, rectSize);

        // 与刷怪逻辑使用同一个玩家引用（Player 组件所在物体），运行时玩家移动圆圈会跟着走
        Transform playerT = GetPlayerTransform();
        if (playerT == null) return;

        Vector3 center = playerT.position;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);//红色

        // Unity 没有现成的圆 Gizmo，用 64 段线段近似画圆
        int segments = 64;
        Vector3 prev = center + new Vector3(minSpawnDistanceFromPlayer, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 next = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * minSpawnDistanceFromPlayer;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
    #endregion
}
