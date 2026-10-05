using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// LevelManager控制波次的开始，结束；告诉其他模块波次是否开始，是否结束，是否失败，是否胜利
/// </summary>
public class LevelManager : MonoBehaviour
{
    #region Path
    public const string WaveDataPath = "ScriptableObject/Level/WaveData";

    #endregion
    [HideInInspector]public static LevelManager Instance;

    List<Stats_Wave> allWaveDatas = new List<Stats_Wave>();//所有波次的数据

    [Tooltip("是否跳过波次等待（编辑器调试用）")]
    public bool skipWaveWait = false;

    [SerializeField] Text WaveDurationText;
    [SerializeField] Text WaveNumberText;

    private Stats_Wave currentWaveData;//本波次的关卡数据
    private int currentWaveNumber = 0;//现在是哪一波
    private float waveRemainingTime; // 波次剩余生存时间

    private bool isWaveActive = false;//波次开始
    private bool isWaveEnded = false;//波次结束
    private bool isGameFailed = false;//是否失败

    private Dictionary<int, Stats_Wave> waveDataDic = new Dictionary<int, Stats_Wave>();

    private void Awake()
    {
        // 单例初始化
        if (Instance == null)
        {
            Instance = this;
            LoadAllWaveData();//启动时加载所有数据
            

        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        
    }

    public static LevelManager GetInstance() 
    {
        if (Instance == null)
        {
            // 查找场景中已有的LevelManager
            Instance = FindObjectOfType<LevelManager>();

            // 如果场景中没有，自动创建
            if (Instance == null)
            {
                GameObject levelManagerObj = new GameObject("LevelManager");
                levelManagerObj.transform.SetParent(GameObject.Find("Managers").transform);//新生成的挂载在Managers下面
                Instance = levelManagerObj.AddComponent<LevelManager>();
                DontDestroyOnLoad(levelManagerObj);
                Debug.Log("LevelManager：场景中未找到实例，已自动创建！");
            }
        }
        return Instance;
    }

    private void Update()
    {
        GameLevelUpdate();
        GameTimeTextUpdate();
    }

    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener("GameFailed", TriggerGameFailed);
        EventCenter.GetInstance().AddEventListener("OnStartGame",OnStartGame);
        EventCenter.GetInstance().AddEventListener("StartNextWave", StartNextWave);
        EventCenter.GetInstance().AddEventListener("ResetGame",ResetGame);
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener("GameFailed", TriggerGameFailed);
        EventCenter.GetInstance().RemoveEventListener("OnStartGame", OnStartGame);
        EventCenter.GetInstance().RemoveEventListener("StartNextWave", StartNextWave);
        EventCenter.GetInstance().RemoveEventListener("ResetGame", ResetGame);
    }

    #region 加载波次数据
    /// <summary>
    /// 加载路径下所有Level数据
    /// </summary>
    void LoadAllWaveData()//加载所有波次数据
    {
        allWaveDatas.Clear();
        waveDataDic.Clear();
        Stats_Wave[] waveData = Resources.LoadAll<Stats_Wave>(WaveDataPath);
        if (waveData == null || waveData.Length == 0)
        {
            Debug.LogWarning($"{WaveDataPath}目录下未找到任何关卡波次数据文件！");
        }
        foreach (Stats_Wave wave in waveData)
        {

            if (waveDataDic.ContainsKey(wave.waveNumber))
            {
                Debug.LogError($"LevelManager：重复的波次号 {wave.waveNumber}，请修正Wave配置！");
                continue;
            }

            allWaveDatas.Add(wave);
            waveDataDic.Add(wave.waveNumber, wave);
            //Debug.Log(wave.enemyPool.Count);//get的地方没问题
        }
        
    }

    

    /// <summary>
    /// 重新加载角色数据（编辑器模式下修改ScriptableObject后刷新）
    /// </summary>
    public void ReloadWaveData()
    {
        LoadAllWaveData();
        Debug.Log("已重新加载关卡波次数据");
    }
    #endregion

    #region 波次生命周期管理

    void SetPlayerMove(bool canMove)
    {
        if (GameObject.Find("Player") != null)
            EventCenter.GetInstance().EventTrigger<bool>("SetPlayerMove", canMove);
    }

    public void OnStartGame() //游戏的入口
    {
        ResetGame();
        //Debug.Log("LevelManager:当前游戏已重置，将重新开始游戏");
        int startWaveNumber = 0;
        StartWave(startWaveNumber);

    }

    /// <summary>
    /// 开始指定波次
    /// </summary>
    /// <param name="waveNumber">波次号(1-20)</param>
    public void StartWave(int waveNumber)//还没有开始第一波的入口
    {
        // 游戏失败未重置 → 禁止开始新波次
        if (isGameFailed)
        {
            Debug.LogWarning($"LevelManager：游戏已失败，无法开始第 {waveNumber} 波，请先调用ResetGame()重置！");
            return;
        }

        // 1. 校验波次号合法性
        if (!waveDataDic.TryGetValue(waveNumber, out Stats_Wave targetWaveData))
        {
            Debug.LogError($"LevelManager：未找到波次号 {waveNumber} 的WaveData配置！");
            return;
        }

        currentWaveNumber = waveNumber;
        currentWaveData = targetWaveData;
        waveRemainingTime = targetWaveData.waveDuration;
        //Debug.Log(currentWaveData.enemyPool.Count);

        ResetEnemySpawnCount();

        // 触发波次开始事件(供UI/刷怪管理器监听)
        EventCenter.GetInstance().EventTrigger("OnWaveStarted", currentWaveData);
        GameWaveNumberUpdate();//刷新当前文本
        //一个字符串只能对应一个事件

        isWaveActive = true;
        isWaveEnded = false;
        SetPlayerMove(true);
    }


    /// <summary>
    /// 结束当前波次
    /// </summary>
    public void EndCurrentWave()
    {
        if (!isWaveActive || isGameFailed) return;

        //触发波次结束事件
        EventCenter.GetInstance().EventTrigger("OnWaveEnded", currentWaveData);

        isWaveActive = false;
        isWaveEnded = true;
        SetPlayerMove(false);
    }


    /// <summary>
    /// 开始下一波
    /// </summary>
    public void StartNextWave()
    {
        if (isGameFailed)
        {
            //Debug.Log("LevelManager：游戏已失败，无法进入下一波！");
            return;
        }

        int nextWaveNumber = currentWaveNumber + 1;
        // 检查是否超出最大波次
        if (!waveDataDic.ContainsKey(nextWaveNumber))
        {
            //Debug.Log("LevelManager：已通关所有波次！");
            //触发胜利事件
            EventCenter.GetInstance().EventTrigger("OnLevelCompleted");
            return;
        }

        StartWave(nextWaveNumber);
    }

    /// <summary>
    /// 重置当前波次的敌人生成计数（防止超数量上限）
    /// </summary>
    private void ResetEnemySpawnCount()
    {
        if (currentWaveData == null || currentWaveData.enemyPool == null) return;

        foreach (var enemy in currentWaveData.enemyPool)
        {
            enemy.spawnedCount = 0;
        }
    }

    #endregion

    #region 游戏失败逻辑
    public void TriggerGameFailed() //Player血量小于等于0触发游戏失败
    {
        if (isGameFailed) return;

        isGameFailed = true;
        isWaveActive = false;
        //Debug.Log($"游戏失败，即将结算本次游戏");
        //Debug.Log($"失败时波次:{currentWaveNumber} | 剩余时间:{waveRemainingTime}秒");
        EventCenter.GetInstance().EventTrigger("GameFailed");
        waveRemainingTime = 0;
        isWaveEnded = true;
        SetPlayerMove(false);
    }
    public void ResetGame()
    {
        isGameFailed = false;
        currentWaveNumber = 0;
        currentWaveData = null;
        waveRemainingTime = 0;
        isWaveActive = false;
        isWaveEnded = false;
        //触发游戏重置事件
        EventCenter.GetInstance().EventTrigger("OnGameReset");
        //Debug.Log("游戏已经重置,可以重新开始游戏");
    }



    #endregion

    #region 游戏更新管理(计时)
    void GameLevelUpdate() 
    {
        // 游戏失败/波次未激活 → 跳过计时
        if (isGameFailed || !isWaveActive || currentWaveData == null) return;

        // 1. 倒计时波次剩余时间
        waveRemainingTime -= Time.deltaTime;
        if (waveRemainingTime <= 0 || skipWaveWait)
        {
            waveRemainingTime = 0;
            EndCurrentWave();
        }
    }

    void GameTimeTextUpdate() 
    {
        if (WaveDurationText == null)
        {
            Debug.LogError($"LevelManager:{WaveDurationText}为空，请重新检查！");
            return;
        }
        if (isWaveActive)
        {
            WaveDurationText.gameObject.SetActive(true);
            WaveDurationText.text = ((int)waveRemainingTime).ToString();
        }
        else 
        {
            WaveDurationText.gameObject.SetActive(false);
        }
    }

    void GameWaveNumberUpdate() 
    {
        if (WaveNumberText != null) 
        {
            WaveNumberText.text = $"第{currentWaveNumber+1}波";
        }
    }
    #endregion

    #region 对外提供的核心参数
    public bool IsWaveActive() => isWaveActive;
    public bool IsWaveEnded() => isWaveEnded;
    public bool IsGameFailed() => isGameFailed;
    public bool IsBossWave()=> currentWaveData.isBossWave;
    public float GetCurrentSpawnInterval()=> currentWaveData.spawnInterval;
    public int GetCurrentSpawnCountPerTick()=>currentWaveData.spawnCountPerTick;
    public int GetCurrentMaxEnemies()=> currentWaveData.maxEnemiesCount;
    public List<Stats_LevelEnemy> GetCurrentEnemySpawnPool()=> currentWaveData.enemyPool;
    public float GetWaveRemainingTime()=> waveRemainingTime;
    public Stats_Wave GetCurrentWaveData()=>currentWaveData;
    public int GetCurrentWaveNumber()=>currentWaveNumber;
    public float GetCurrentShineTime()=>currentWaveData.shineTime;
    #endregion

}
