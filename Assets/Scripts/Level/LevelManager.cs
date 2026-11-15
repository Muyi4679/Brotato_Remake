using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// LevelManager：控制波次的初始化，加载所有波次数据，管理怪物是否刷新、波次是否开始/结束、游戏是否失败或胜利。
/// </summary>
public class LevelManager : MonoBaseManager<LevelManager>
{
    #region Path
    public const string WaveDataPath = "ScriptableObject/Level/WaveData";

    #endregion

    List<Stats_Wave> allWaveDatas = new List<Stats_Wave>();//所有波次数据

    [Tooltip("是否跳过波次等待（编辑器调试用）")]
    public bool skipWaveWait = false;

    [Header("刷怪压力倍率（整体调节，不改波次资产也能加难度）")]
    [Tooltip("刷怪间隔倍率：0.5 表示刷怪速度 ×2，越小刷得越快")]
    [Range(0.1f, 1f)] public float spawnIntervalMultiplier = 0.5f;
    [Tooltip("每次刷怪个数倍率")]
    [Range(1f, 5f)] public float spawnCountMultiplier = 2f;
    [Tooltip("同屏上限倍率：同时影响波次总上限与每种敌人的同屏上限")]
    [Range(1f, 5f)] public float maxEnemiesMultiplier = 2f;

    [SerializeField] Text WaveDurationText;
    [SerializeField] Text WaveNumberText;

    private Stats_Wave currentWaveData;//当前波次的波次数据
    private int currentWaveNumber = 0;//当前是第几波
    private float waveRemainingTime; // 波次剩余持续时间

    private bool isWaveActive = false;//波次是否开始
    private bool isWaveEnded = false;//波次是否结束
    private bool isGameFailed = false;//是否失败

    private Dictionary<int, Stats_Wave> waveDataDic = new Dictionary<int, Stats_Wave>();

    // 单例初始化（由基类 Awake 在确认本实例唯一后调用）：启动时加载所有波次
    protected override void OnInit()
    {
        LoadAllWaveData();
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

    #region 波次数据加载
    /// <summary>
    /// 加载路径下所有 Wave 数据
    /// </summary>
    void LoadAllWaveData()//加载所有波次数据
    {
        allWaveDatas.Clear();
        waveDataDic.Clear();
        Stats_Wave[] waveData = Resources.LoadAll<Stats_Wave>(WaveDataPath);
        if (waveData == null || waveData.Length == 0)
        {
            Debug.LogWarning($"{WaveDataPath} 目录下未找到任何波次数据类型文件");
        }
        foreach (Stats_Wave wave in waveData)
        {

            if (waveDataDic.ContainsKey(wave.waveNumber))
            {
                Debug.LogError($"LevelManager：存在重复的波次号 {wave.waveNumber}，请检查 Wave 配置");
                continue;
            }

            allWaveDatas.Add(wave);
            waveDataDic.Add(wave.waveNumber, wave);
        }

    }



    /// <summary>
    /// 重新加载波次数据（编辑器模式下修改 ScriptableObject 后刷新用）
    /// </summary>
    public void ReloadWaveData()
    {
        LoadAllWaveData();
        Debug.Log("波次记录已重新加载");
    }
    #endregion

    #region 波次状态控制

    void SetPlayerMove(bool canMove)
    {
        if (GameObject.Find("Player") != null)
            EventCenter.GetInstance().EventTrigger<bool>("SetPlayerMove", canMove);
    }

    public void OnStartGame() //游戏刚开始
    {
        ResetGame();
        int startWaveNumber = 0;
        StartWave(startWaveNumber);

    }

    /// <summary>
    /// 开始指定波次
    /// </summary>
    /// <param name="waveNumber">波次号(0-19)</param>
    public void StartWave(int waveNumber)//用户开启某一波
    {
        // 游戏失败状态下，禁止开启新的波次
        if (isGameFailed)
        {
            Debug.LogWarning($"LevelManager：游戏已失败，无法开始第 {waveNumber} 波，请先调用 ResetGame() 重置");
            return;
        }

        // 校验波次号是否合理
        if (!waveDataDic.TryGetValue(waveNumber, out Stats_Wave targetWaveData))
        {
            Debug.LogError($"LevelManager：未找到波次号 {waveNumber} 的 WaveData 配置");
            return;
        }

        currentWaveNumber = waveNumber;
        currentWaveData = targetWaveData;
        waveRemainingTime = targetWaveData.waveDuration;

        ResetEnemySpawnCount();

        // 触发波次开始事件（供 UI/刷怪等监听）
        EventCenter.GetInstance().EventTrigger("OnWaveStarted", currentWaveData);
        GameWaveNumberUpdate();//刷新新的波次号
        //一个波次号只能对应一个事件

        isWaveActive = true;
        isWaveEnded = false;
        SetPlayerMove(true);
    }


    /// <summary>
    /// 读档恢复到"两波之间"的状态（商店阶段 / 选增益阶段共用）：
    /// 把波次状态设定为"第 waveNumber 波已结束、等待玩家出发进入下一波"，
    /// 不触发 OnWaveStarted，因此不会重新刷怪。返回是否恢复成功。
    /// </summary>
    public bool ResumeWaveEndedState(int waveNumber)
    {
        if (!waveDataDic.TryGetValue(waveNumber, out Stats_Wave targetWaveData))
        {
            Debug.LogError($"LevelManager：未找到波次号 {waveNumber} 的 WaveData 配置");
            return false;
        }

        isGameFailed = false;
        currentWaveNumber = waveNumber;
        currentWaveData = targetWaveData;
        waveRemainingTime = 0;
        isWaveActive = false;
        isWaveEnded = true;
        ResetEnemySpawnCount();
        // 同一局内"返回主菜单 → 继续游戏"时场上可能还残留上一波的敌人，这里清干净
        if (EnemyManager.Instance != null) EnemyManager.Instance.ClearAllEnemies();
        GameWaveNumberUpdate();
        SetPlayerMove(false);//商店阶段玩家原地不动
        return true;
    }

    /// <summary>
    /// 结束当前波次
    /// </summary>
    public void EndCurrentWave()
    {
        if (!isWaveActive || isGameFailed) return;

        AudioManager.PlaySfx("end_wave");
        //触发波次结束事件
        EventCenter.GetInstance().EventTrigger("OnWaveEnded", currentWaveData);

        isWaveActive = false;
        isWaveEnded = true;
        SetPlayerMove(false);
    }


    /// <summary>
    /// 当前是否为最后一波：打完直接结算胜利，不再进升级选择与商店。
    /// </summary>
    public bool IsLastWave()
    {
        if (currentWaveData == null) return false;
        return !waveDataDic.ContainsKey(currentWaveNumber + 1);
    }

    /// <summary>
    /// 开始下一波
    /// </summary>
    public void StartNextWave()
    {
        if (isGameFailed)
        {
            return;
        }

        int nextWaveNumber = currentWaveNumber + 1;
        // 判断是否波次超过最大值
        if (!waveDataDic.ContainsKey(nextWaveNumber))
        {
            //触发通关事件
            EventCenter.GetInstance().EventTrigger("OnLevelCompleted");
            return;
        }

        // 出发前存档并备份：正式存档记下"这一波开始前"的商店状态，
        // 备份留一份副本，结算面板选"重试/重新开始"时用它还原
        SaveManager saveManager = SaveManager.GetOrCreateInstance();
        if (saveManager != null)
        {
            saveManager.SaveGame();
            saveManager.BackupSave();
        }

        StartWave(nextWaveNumber);
    }

    /// <summary>
    /// 重开当前这一波（结算面板"重新开始 / 重试"用）：
    /// 清掉失败标记后从本波开头重新刷怪，角色、武器、金币等进度全部保留。
    /// </summary>
    public void RestartCurrentWave()
    {
        if (currentWaveData == null)
        {
            // 极端兜底：没有波次数据时按开新局处理
            OnStartGame();
            return;
        }

        isGameFailed = false;
        isWaveActive = false;
        isWaveEnded = false;
        waveRemainingTime = 0;

        StartWave(currentWaveNumber);
    }

    /// <summary>
    /// 把当前波次的敌人生成计数重新置零，防止残留数据干扰下一波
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
    public void TriggerGameFailed() //Player血量小于等于0时触发游戏失败
    {
        if (isGameFailed) return;

        isGameFailed = true;
        isWaveActive = false;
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
    }



    #endregion

    #region 游戏状态更新(实时)
    void GameLevelUpdate()
    {
        // 游戏失败/波次未开始 → 不计时
        if (isGameFailed || !isWaveActive || currentWaveData == null) return;

        // 1. 波次倒计时剩余时间
        waveRemainingTime -= Time.deltaTime;
        if (waveRemainingTime <= 0 || skipWaveWait)
        {
            waveRemainingTime = 0;
            EndCurrentWave();
        }
    }

    int lastShownSeconds = -1;//上次写入 UI 的倒计时整数秒，避免每帧 ToString 产生垃圾并刷新 UI

    void GameTimeTextUpdate()
    {
        if (WaveDurationText == null)
        {
            Debug.LogError($"LevelManager：{WaveDurationText} 为空，请检查设置");
            return;
        }
        if (isWaveActive)
        {
            if (!WaveDurationText.gameObject.activeSelf)
                WaveDurationText.gameObject.SetActive(true);

            int seconds = (int)waveRemainingTime;
            if (seconds != lastShownSeconds)
            {
                lastShownSeconds = seconds;
                WaveDurationText.text = seconds.ToString();
            }
        }
        else
        {
            lastShownSeconds = -1;
            if (WaveDurationText.gameObject.activeSelf)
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

    #region 对外提供的函数接口
    public bool IsWaveActive() => isWaveActive;
    public bool IsWaveEnded() => isWaveEnded;
    public bool IsGameFailed() => isGameFailed;
    public bool IsBossWave()=> currentWaveData.isBossWave;
    public float GetCurrentSpawnInterval()=> currentWaveData.spawnInterval * spawnIntervalMultiplier;
    public int GetCurrentSpawnCountPerTick()=> Mathf.Max(1, Mathf.RoundToInt(currentWaveData.spawnCountPerTick * spawnCountMultiplier));
    public int GetCurrentMaxEnemies()=> Mathf.Max(1, Mathf.RoundToInt(currentWaveData.maxEnemiesCount * maxEnemiesMultiplier));
    /// <summary>
    /// 某种敌人的同屏存活上限（已按全局倍率放大）。不放大这里的话，
    /// 波次总上限翻倍后仍会被单个敌人类型的 maxCountPerWave 卡住。
    /// </summary>
    public int GetEnemyTypeMaxCount(Stats_Enemy enemy)
    {
        if (enemy == null) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(enemy.maxCountPerWave * maxEnemiesMultiplier));
    }
    public List<Stats_Enemy> GetCurrentEnemySpawnPool()=> currentWaveData.enemyPool;
    public float GetWaveRemainingTime()=> waveRemainingTime;
    public Stats_Wave GetCurrentWaveData()=>currentWaveData;
    public int GetCurrentWaveNumber()=>currentWaveNumber;
    public float GetCurrentShineTime()=>currentWaveData.shineTime;
    #endregion

}
