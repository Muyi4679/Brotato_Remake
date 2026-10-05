using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;
using static UnityEngine.EventSystems.EventTrigger;

public class EnemyManager : MonoBehaviour//负责与LevelManager联动进行刷怪
{
    [HideInInspector]public static EnemyManager Instance;
    [HideInInspector]public static LevelManager levelManager;

    [Tooltip("是否禁用敌人生成（编辑器测试用）")]
    public bool disableSpawn = false;

    public List<Stats_LevelEnemy> currentWaveEnemyPool =new List<Stats_LevelEnemy>();//本波要刷出的怪物，每次波次重置
    //key=敌人类型名，value=Stats_LevelEnemy数据
    public Dictionary<string, Stats_LevelEnemy> currentWaveEnemyDic =new Dictionary<string, Stats_LevelEnemy>();

    [SerializeField] GameObject spawnMark;//生成敌人前的预警标记
    [SerializeField]float shineTime;
    [SerializeField, Tooltip("不生成怪物的半径：Player 周围该圆形范围内不会刷新怪物")]
    float minSpawnDistanceFromPlayer = 5f;//玩家周围不刷怪的圆形范围半径
    [HideInInspector] public Transform enemyParent;//enemy的父物体

    [SerializeField] List<Enemy> activeEnemies;//场上还存活的敌人
    private float spawnTimer;//刷怪间隔计时

    Transform playerTransform;//实际移动的玩家 Transform（Player 组件所在物体，缓存用）

    //游戏失败后停止刷怪标志
    private bool isGameFailed = false;

    private void Awake()//单例
    {
        // 单例初始化
        if (Instance == null)
        {
            Instance = this;

        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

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
        levelManager = LevelManager.GetInstance();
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


    }

    void OnWaveEnded(Stats_Wave waveStat)
    {
        if (isGameFailed) return;
        ClearAllEnemies();

    }


    /// <summary>
    /// 深拷贝怪物池，避免修改SO文件中的spawnedCount数据
    /// </summary>
    /// <param name="currentPoolData">本波怪物信息</param>
    private List<Stats_LevelEnemy> DeepCopyCurrentEnemyPool(List<Stats_LevelEnemy> originalPool)
    {
        //print(originalPool.Count);
        List<Stats_LevelEnemy> newPool = new List<Stats_LevelEnemy>();
        if (originalPool == null) return newPool;
        foreach (var original in originalPool)
        {
            if (original == null)
            {
                Debug.LogWarning("EnemyManager:检测到空的Stats_LevelEnemy实例");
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

    void SpawnNormalEnemy()
    {
        List<Stats_LevelEnemy> normalEnemyPool = new List<Stats_LevelEnemy>();
        foreach (var enemy in currentWaveEnemyPool) //选出怪物池中Normal的怪物
        {
            if (enemy.enemyType == EnemyType.Normal)
            {
                normalEnemyPool.Add(enemy);
            }
        }
        if (normalEnemyPool == null || normalEnemyPool.Count == 0)
        {
            Debug.LogWarning($"EnemyManager:当前波次没有普通敌人，请检查配置");
            return;
        }
        //从当前波次的敌人池中按权重选取
        Stats_LevelEnemy spawnedEnemy = SelectEnemyByWeight(normalEnemyPool);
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

    Vector2 SelectRandomSpawnPosition()
    {
        // 实际移动的是挂 Player 组件的子物体（根物体 PlayerObj 虽带 Player 标签但始终在原点）
        Transform playerT = GetPlayerTransform();

        const int maxAttempts = 20;//最多重试次数，防止死循环
        for (int i = 0; i < maxAttempts; i++)
        {
            Vector2 pos = new Vector2(Random.Range(-11,11),Random.Range(-12,12));
            //没有玩家引用时不做距离限制
            if (playerT == null || Vector2.Distance(pos, playerT.position) >= minSpawnDistanceFromPlayer)
            {
                return pos;
            }
        }

        //重试用尽仍落在排除区内：把点沿远离玩家的方向推到半径边界之外
        Vector2 fallback = new Vector2(Random.Range(-11,11),Random.Range(-12,12));
        if (playerT != null)
        {
            Vector2 dir = (fallback - (Vector2)playerT.position).normalized;//远离玩家的方向
            if (dir == Vector2.zero) dir = Vector2.right;
            fallback = (Vector2)playerT.position + dir * (minSpawnDistanceFromPlayer + 0.5f);
            fallback.x = Mathf.Clamp(fallback.x, -11f, 11f);//保持在场地范围内
            fallback.y = Mathf.Clamp(fallback.y, -12f, 12f);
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
            obj.transform.position = position;
            PushShineMark(shineTime, obj, callBack);
        });
    }

    void PushShineMark(float shineTime,GameObject mark,UnityAction callBack)
    {
        if (LevelManager.GetInstance().IsWaveActive())
        {
            StartCoroutine(PushShineMarkCoroutine(shineTime, mark, callBack));
        }
    }

    IEnumerator PushShineMarkCoroutine(float shineTime, GameObject mark, UnityAction callBack)
    {
        yield return new WaitForSeconds(shineTime);
        callBack?.Invoke();
        PoolManager.GetInstance().PushObj(mark.name,mark);

    }

    Stats_LevelEnemy SelectEnemyByWeight(List<Stats_LevelEnemy> currentPool) //按权重选取要刷的怪物
    {
        if (isGameFailed || currentPool == null) return null;
        //选取未达到数量上限的敌人
        List<Stats_LevelEnemy> availableEnemies = new List<Stats_LevelEnemy>();
        int totalWeight = 0;
        foreach (Stats_LevelEnemy enemy in currentPool )
        {
            if (enemy.spawnedCount < enemy.maxCountPerWave)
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

    void InstanciateEnemy(Stats_LevelEnemy enemyData,Vector2 position)
    {
        //Debug.Log(enemyData);
        GameObject enemyGameObject = enemyData.enemyGameObject;
        if (enemyGameObject == null)
        {
            Debug.LogError($"{enemyData.name}的enemyGameObject为空，请检查设置");
            return;
        }
        //从PoolManager池取实例，注意StatID是否同
        if (PoolManager.GetInstance().CheckObj(enemyData.enemyID))
        {
            PoolManager.GetInstance().GetObj(enemyData.enemyID, (obj) =>
            {
                Enemy enemyComponent;
                if (obj.TryGetComponent<Enemy>(out enemyComponent)) /*把Enemy保存到enemyComponent中*/
                {
                    obj.transform.parent = enemyParent;
                    enemyComponent.EnemyStatChoose(enemyData.StatID);
                    obj.name=enemyData.enemyID;
                    obj.transform.position = position;
                    activeEnemies.Add(enemyComponent);
                }
                else
                {
                    Debug.LogError($"无法从StatID为{enemyData.StatID}的物体上获取到Enemy组件，请检查配置!");
                }

            });
        }
        else
        {
            PoolManager.GetInstance().GetObj(enemyGameObject, (obj) =>
            {
                Enemy enemyComponent;
                if (obj.TryGetComponent<Enemy>(out enemyComponent)) /*把Enemy保存到enemyComponent中*/
                {
                    obj.transform.parent = enemyParent;
                    enemyComponent.EnemyStatChoose(enemyData.StatID);
                    obj.name = enemyData.enemyID;
                    obj.transform.position = position;
                    activeEnemies.Add(enemyComponent);//加入activeEnemies列表
                }
                else
                {
                    Debug.LogError($"无法从StatID为{enemyData.StatID}的物体上获取到Enemy组件，请检查配置!");
                }
            });
        }
    }
    #endregion

    #region 敌人管理
    public void ClearAllEnemies() //波次结束时，清空所有的存活敌人
    {
        List<Enemy> enemiesToClear= new List<Enemy>(activeEnemies);
        foreach (Enemy enemy in enemiesToClear)
        {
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
