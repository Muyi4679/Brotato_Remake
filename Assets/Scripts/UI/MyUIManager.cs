using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class MyUIManager : MonoBaseManager<MyUIManager>
{
    [Header("面板")]
    public GameObject testPanel;//调试面板
    public GameObject shopPanel;//商店面板
    public GameObject InGamePanel;//游戏中UI面板
    public GameObject charChoosePanel;//角色选择面板
    public GameObject weaponSelectPanel;//武器选择面板
    public GameObject upgradePanel;//升级选择面板（波次结束选增益；留空则自动按名字在 Canvas 下查找）
    public GameObject statsPanel;//属性面板（商店右侧 StatsPanel，挂在 ShopPanel 下；留空则自动查找）
    public GameObject hudPanel;//常驻 HUD（血条/经验条/金币图标与数字；物体已改名为 StatsPanel）
    public GameObject resultPanel;//结算面板（胜利/失败；留空则 OnInit 中按名字在 Canvas 下查找）

    [Header("暂停")]
    public GameObject pausePanel;//暂停面板（Canvas 直接子物体，独立开关）
    public GameObject settingsPanel;//设置面板（Canvas 直接子物体，独立开关）

    // 暂停面板按钮（OnInit 中按名字自动绑定，无需手动拖引用）
    Button pauseResumeBtn;
    Button pauseRestartBtn;
    Button pauseEndRunBtn;
    Button pauseSettingsBtn;
    Button pauseMainMenuBtn;

    //public GameObject gameFailedPanel;// 游戏失败面板

    [Header("按钮")]
    public Button startGameBtn;

    // 继续游戏按钮（TestPanel 下名为 ContinueButton，OnInit 中自动查找绑定，无需手动拖引用）
    Button continueGameBtn;

    // 退出游戏按钮（TestPanel 下名为 QuitButton，OnInit 中自动查找绑定）
    Button quitGameBtn;

    // 主菜单设置按钮（TestPanel 下名为 SettingsButton，OnInit 中自动查找绑定）
    Button settingsMenuBtn;

    [Header("血条")]
    [SerializeField] Text BloodText;
    [SerializeField] Image BloodImageRed;
    [SerializeField] Image BloodImageWhite;

    [Header("经验条")]
    [Tooltip("XpImageBackground 根物体（可选；留空则自动按名字查找）")]
    [SerializeField] Transform xpBarRoot;
    [Tooltip("经验条绿色填充 Image（自动查找兜底，也可手动拖）")]
    [SerializeField] Image XPFillImage;
    [Tooltip("经验条白色背景 Image（平滑跟随层，可选；留空则不启用平滑过渡）")]
    [SerializeField] Image XPBackgroundImage;
    [Tooltip("等级文字（显示 Lv.N；自动查找兜底，也可手动拖）")]
    [SerializeField] Text LevelText;

    Player player;

    // 血条文本缓存：只有整数血量的显示值变化时才重建字符串并写入 UI
    int lastHealthShown = -1;
    int lastMaxHealthShown = -1;

    // 结算面板脚本（面板物体常驻 inactive，由本类在结算事件里拉起）
    GameResultPanelUI resultUI;

    // 游戏开始判定：角色选择与武器选择都完成后，游戏才会正式开始（触发 OnStartGame）
    private bool isCharacterSelected = false;//是否已完成角色选择
    private bool isWeaponSelected = false;//是否已完成武器选择

    // 暂停状态
    private bool isPaused;

    // 单例初始化（由基类 Awake 在确认本实例唯一后调用）
    protected override void OnInit()
    {
        player = GameObject.Find("Player").GetComponent<Player>();
        // 确保 XPManager 存在（如果没挂在场景里就自动创建，和 CharacterSelectManager 同模式）
        XPManager.GetOrCreateInstance();
        // 确保 UpgradeManager 存在（升级词条计数/抽卡/应用）
        UpgradeManager.GetOrCreateInstance();
        // 确保 SaveManager 存在（对局存档：每波开始自动存档）
        SaveManager.GetOrCreateInstance();
        // 继续游戏按钮自动绑定，并按是否存在存档控制显隐
        if (continueGameBtn == null && testPanel != null)
        {
            Transform continueT = testPanel.transform.Find("ContinueButton");
            if (continueT != null) continueGameBtn = continueT.GetComponent<Button>();
        }
        // 退出游戏按钮自动绑定
        if (quitGameBtn == null && testPanel != null)
        {
            Transform quitT = testPanel.transform.Find("QuitButton");
            if (quitT != null) quitGameBtn = quitT.GetComponent<Button>();
        }
        // 主菜单设置按钮自动绑定
        if (settingsMenuBtn == null && testPanel != null)
        {
            Transform settingsT = testPanel.transform.Find("SettingsButton");
            if (settingsT != null) settingsMenuBtn = settingsT.GetComponent<Button>();
        }
        UpdateContinueButtonVisibility();
        TryAutoBindXPBar();
        // 属性面板（商店右侧）：场景里名为 StatsPanel，挂在 ShopPanel 下，没拖引用就在 ShopPanel 里按名字查找
        if (statsPanel == null && shopPanel != null)
        {
            Transform foundStats = shopPanel.transform.Find("StatsPanel");
            if (foundStats != null) statsPanel = foundStats.gameObject;
        }
        // 常驻 HUD（血条/经验条/金币）：原名 HUD，现已改名为 StatsPanel（Canvas 直接子物体）
        if (hudPanel == null) hudPanel = FindCanvasChild("StatsPanel");
        // 结算面板：Canvas 下名为 GameResultPanel
        if (resultPanel == null) resultPanel = FindCanvasChild("GameResultPanel");
        // 面板物体默认 inactive，事件由本类监听后再调用它的 Show
        if (resultPanel != null) resultUI = resultPanel.GetComponent<GameResultPanelUI>();

        // 暂停 / 设置面板：Canvas 下的独立面板，不再依赖 PauseMenu
        if (pausePanel == null) pausePanel = FindCanvasChild("PausePanel");
        if (settingsPanel == null) settingsPanel = FindCanvasChild("SettingsPanel");
        BindPausePanel();
        // 主菜单的“设置”按钮：直接打开独立的设置面板
        HookButton(settingsMenuBtn, OnClickShowSettings);

        // 主菜单：游戏未开始时显示 TestPanel；一旦开局由 HideAllPanels 关闭，
        // 之后只有在返回主菜单（ReturnToMainMenu）时才重新弹出，游戏中不会出现
        SetPanel(testPanel, true);
    }

    /// <summary>
    /// 经验条 UI 自动绑定：
    /// 如果 Inspector 里没手动拖引用，就从 XpImageBackground 根物体的子物体里按颜色/类型自动查找。
    /// 查找规则：绿色 Image → XPFillImage，白色 Image → XPBackgroundImage，Text → LevelText。
    /// </summary>
    void TryAutoBindXPBar()
    {
        // 还需要绑定什么就自动查什么（Inspector 里拖了的就不覆盖）
        bool needFill = XPFillImage == null;
        bool needBg = XPBackgroundImage == null;
        bool needText = LevelText == null;

        if (!needFill && !needBg && !needText) return; // 全绑好了，跳过

        // 找根物体
        Transform root = xpBarRoot;
        if (root == null)
        {
            GameObject go = GameObject.Find("XpImageBackground");
            if (go != null) root = go.transform;
        }

        if (root == null)
        {
            Debug.LogWarning("MyUIManager：找不到 XpImageBackground 物体，经验条 UI 无法自动绑定");
            return;
        }

        // 找所有子物体的 Image 和 Text
        Image[] images = root.GetComponentsInChildren<Image>(true);
        foreach (Image img in images)
        {
            Color c = img.color;
            bool isGreen = c.g > 0.5f && c.r < 0.5f && c.b < 0.5f;
            bool isWhite = c.r > 0.8f && c.g > 0.8f && c.b > 0.8f;

            if (needFill && isGreen)
            {
                XPFillImage = img;
                needFill = false;
            }
            else if (needBg && isWhite && img != XPFillImage)
            {
                XPBackgroundImage = img;
                needBg = false;
            }
        }

        if (needText)
        {
            Text[] texts = root.GetComponentsInChildren<Text>(true);
            if (texts.Length > 0)
            {
                LevelText = texts[0];
            }
            else
            {
                // XpImageBackground 下没有 Text，尝试找场景里任意带 "Lv." 的文本或 ExpImage 下的 Text
                Text allText = null;
                GameObject[] allGOs = Resources.FindObjectsOfTypeAll<GameObject>();
                foreach (GameObject go in allGOs)
                {
                    if (!go.name.Contains("Exp") && !go.name.Contains("Level")) continue;
                    Text t = go.GetComponentInChildren<Text>(true);
                    if (t != null) { allText = t; break; }
                }
                if (allText != null) LevelText = allText;
            }
        }

        Debug.Log($"MyUIManager：经验条自动绑定 — Fill={(XPFillImage != null ? XPFillImage.name : "未找到")}, " +
                  $"Bg={(XPBackgroundImage != null ? XPBackgroundImage.name : "未找到")}, " +
                  $"Text={(LevelText != null ? LevelText.name : "未找到")}");
    }

    /// <summary>
    /// 暂停面板绑定：PausePanel / SettingsPanel 现在是 Canvas 下的独立面板，
    /// 由本类统一负责显隐与按钮接线（不再需要 PauseMenu）。
    /// </summary>
    void BindPausePanel()
    {
        if (pausePanel == null)
        {
            Debug.LogError("[MyUIManager] 找不到 PausePanel，暂停菜单无法工作");
            return;
        }
        pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        pauseResumeBtn = FindButton(pausePanel.transform, "Btn_Continue");
        pauseRestartBtn = FindButton(pausePanel.transform, "Btn_Restart");
        pauseEndRunBtn = FindButton(pausePanel.transform, "Btn_EndRun");
        pauseSettingsBtn = FindButton(pausePanel.transform, "Btn_Settings");
        pauseMainMenuBtn = FindButton(pausePanel.transform, "Btn_MainMenu");

        HookButton(pauseResumeBtn, OnPauseResume);
        HookButton(pauseRestartBtn, OnPauseRestartWave);
        HookButton(pauseEndRunBtn, OnPauseEndRun);
        HookButton(pauseSettingsBtn, OnClickShowSettings);
        HookButton(pauseMainMenuBtn, OnPauseBackToMenu);
    }

    Button FindButton(Transform root, string childName)
    {
        Transform t = root.Find(childName);
        return t != null ? t.GetComponent<Button>() : null;
    }

    /// <summary>统一按钮接线：先播 UI 点击音，再执行业务逻辑</summary>
    void HookButton(Button btn, UnityAction action)
    {
        if (btn == null) return;
        btn.onClick.AddListener(() =>
        {
            AudioManager.PlaySfx("ui_click");
            action();
        });
    }

    // 打开独立的设置面板（主菜单与暂停面板共用；不隐藏暂停面板，关掉设置后自然回到原界面）
    void OnClickShowSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    void OnPausePanelShow()
    {
        if (pausePanel != null) pausePanel.SetActive(true);
    }

    void OnPausePanelHide()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    void OnPausePanelToggle()
    {
        if (pausePanel != null && pausePanel.activeSelf) OnPausePanelHide();
        else OnPausePanelShow();
    }

    private void OnEnable()
    {
        if (startGameBtn != null) startGameBtn.onClick.AddListener(OnClickStartGame);
        if (continueGameBtn != null) continueGameBtn.onClick.AddListener(OnClickContinueGame);
        if (quitGameBtn != null) quitGameBtn.onClick.AddListener(OnClickQuitGame);
        //if (nextWaveBtn != null) nextWaveBtn.onClick.AddListener(OnClickNextWave);
        //if (restartGameBtn != null) restartGameBtn.onClick.AddListener(OnClickRestartGame);

        EventCenter.GetInstance().AddEventListener("GameFailed", OnGameFailed);
        EventCenter.GetInstance().AddEventListener("OnLevelCompleted", OnLevelCompleted);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
        // 升级全部选完：关闭升级面板并打开商店
        EventCenter.GetInstance().AddEventListener(UpgradeManager.OffersFinishedEvent, OnUpgradeOffersFinished);
        // 经验变化：更新经验条 fillAmount
        EventCenter.GetInstance().AddEventListener<float, float>(XPManager.XPChangedEvent, OnXPChanged);
        // 等级变化：更新等级文字
        EventCenter.GetInstance().AddEventListener<int>(XPManager.LevelChangedEvent, OnLevelChanged);

        // 暂停菜单按钮事件 —— 按钮由 BindPausePanel 直接接线，这里处理游戏逻辑
        EventCenter.GetInstance().AddEventListener("PauseResume", OnPauseResume);
        EventCenter.GetInstance().AddEventListener("PauseRestartWave", OnPauseRestartWave);
        EventCenter.GetInstance().AddEventListener("PauseEndRun", OnPauseEndRun);
        EventCenter.GetInstance().AddEventListener("PauseBackToMenu", OnPauseBackToMenu);

        // 暂停面板显隐（DoPause / DoResume 广播）
        EventCenter.GetInstance().AddEventListener("PauseShow", OnPausePanelShow);
        EventCenter.GetInstance().AddEventListener("PauseHide", OnPausePanelHide);
        EventCenter.GetInstance().AddEventListener("PauseToggle", OnPausePanelToggle);

        // 读档恢复到商店 / 选增益阶段
        EventCenter.GetInstance().AddEventListener(SaveManager.ResumeShopEvent, OnResumeShopStage);
        EventCenter.GetInstance().AddEventListener(SaveManager.ResumeUpgradeEvent, OnResumeUpgradeStage);
    }

    private void OnDisable()
    {
        if (startGameBtn != null) startGameBtn.onClick.RemoveListener(OnClickStartGame);
        if (continueGameBtn != null) continueGameBtn.onClick.RemoveListener(OnClickContinueGame);
        if (quitGameBtn != null) quitGameBtn.onClick.RemoveListener(OnClickQuitGame);
        //if (nextWaveBtn != null) nextWaveBtn.onClick.RemoveListener(OnClickNextWave);
        //if (restartGameBtn != null) restartGameBtn.onClick.RemoveListener(OnClickRestartGame);

        EventCenter.GetInstance().RemoveEventListener("GameFailed", OnGameFailed);
        EventCenter.GetInstance().RemoveEventListener("OnLevelCompleted", OnLevelCompleted);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
        EventCenter.GetInstance().RemoveEventListener(UpgradeManager.OffersFinishedEvent, OnUpgradeOffersFinished);
        EventCenter.GetInstance().RemoveEventListener<float, float>(XPManager.XPChangedEvent, OnXPChanged);
        EventCenter.GetInstance().RemoveEventListener<int>(XPManager.LevelChangedEvent, OnLevelChanged);

        EventCenter.GetInstance().RemoveEventListener("PauseResume", OnPauseResume);
        EventCenter.GetInstance().RemoveEventListener("PauseRestartWave", OnPauseRestartWave);
        EventCenter.GetInstance().RemoveEventListener("PauseEndRun", OnPauseEndRun);
        EventCenter.GetInstance().RemoveEventListener("PauseBackToMenu", OnPauseBackToMenu);

        EventCenter.GetInstance().RemoveEventListener("PauseShow", OnPausePanelShow);
        EventCenter.GetInstance().RemoveEventListener("PauseHide", OnPausePanelHide);
        EventCenter.GetInstance().RemoveEventListener("PauseToggle", OnPausePanelToggle);
        EventCenter.GetInstance().RemoveEventListener(SaveManager.ResumeShopEvent, OnResumeShopStage);
        EventCenter.GetInstance().RemoveEventListener(SaveManager.ResumeUpgradeEvent, OnResumeUpgradeStage);

    }

    private void Update()
    {
        //HandleDebugKeys();

        // ESC 暂停/恢复（已暂停状态下 ESC 永远有效；未暂停时需要阶段判定）
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused)
            {
                OnPauseResume();
            }
            else if (CanPause())
            {
                DoPause();
            }
        }

        if (LevelManager.Instance.IsWaveActive())
        {
            ChangeHealthBar();
            ChangeXPBar();
        }
    }

    // 判定当前是否允许暂停 —— 主菜单/角色选择/武器选择/升级面板打开时不允许
    bool CanPause()
    {
        if (testPanel != null && testPanel.activeSelf) return false;
        if (charChoosePanel != null && charChoosePanel.activeSelf) return false;
        if (weaponSelectPanel != null && weaponSelectPanel.activeSelf) return false;
        if (upgradePanel != null && upgradePanel.activeSelf) return false;
        // 商店面板打开时也允许暂停（购买过程中可以暂停看属性）
        return true;
    }

    // 执行暂停：冻结时间 + 禁止玩家移动 + 广播 PauseShow 打开暂停面板
    void DoPause()
    {
        isPaused = true;
        Time.timeScale = 0f;
        SetPlayerMove(false);
        Debug.Log("[MyUIManager] DoPause — Time.timeScale=0, 触发 PauseShow");
        EventCenter.GetInstance().EventTrigger("PauseShow");
    }

    // 执行恢复：恢复时间 + 允许玩家移动 + 广播 PauseHide 关闭暂停面板
    void DoResume()
    {
        isPaused = false;
        Time.timeScale = 1f;
        SetPlayerMove(true);
        EventCenter.GetInstance().EventTrigger("PauseHide");
    }

    // ========================================================
    // 暂停面板按钮事件处理（按钮在 BindPausePanel 里接线，这里统一调度）
    // ========================================================

    void OnPauseResume()
    {
        DoResume();
    }

    void OnPauseRestartWave()
    {
        DoResume();
        if (LevelManager.Instance == null) return;

        Player player = GameObject.Find("Player")?.GetComponent<Player>();
        if (player != null && player.playerStats != null)
            player.currentHealth = player.playerStats.maxHealth;
        if (EnemyManager.Instance != null) EnemyManager.Instance.ClearAllEnemies();

        LevelManager.Instance.StartWave(LevelManager.Instance.GetCurrentWaveNumber());
    }

    /// <summary>
    /// 结算面板"重新开始 / 重试"：恢复时间轴、复活并补满血量、清掉场上敌人，
    /// 然后从刚刚结束的这一波开头重新开始（角色、武器、金币等进度保留）。
    /// </summary>
    public void RestartCurrentWave()
    {
        DoResume();
        if (LevelManager.Instance == null) return;

        Player player = GameObject.Find("Player")?.GetComponent<Player>();
        if (player != null) player.ReviveForRestart();

        if (EnemyManager.Instance != null) EnemyManager.Instance.PrepareForRestart();

        LevelManager.Instance.RestartCurrentWave();
    }

    void OnPauseEndRun()
    {
        // 主动结束对局：恢复时间让结算面板正常响应，暂停菜单先收起来，删档，触发 GameFailed 让结算面板弹出
        Time.timeScale = 1f;
        isPaused = false;
        SetPlayerMove(true);
        EventCenter.GetInstance().EventTrigger("PauseHide");
        // 主动结束视为弃局，删除存档（死亡保留存档可重试）
        SaveManager.GetOrCreateInstance().DeleteSave();
        if (LevelManager.Instance != null) LevelManager.Instance.TriggerGameFailed();
        // 不调 ReturnToMainMenu —— 结算面板 GameResultPanelUI.Show(false) 会自己展示面板
    }

    void OnPauseBackToMenu()
    {
        DoResume();
        EventCenter.GetInstance().EventTrigger("ResetGame");
        ReturnToMainMenu();
    }

    void SetPlayerMove(bool canMove)
    {
        if(GameObject.Find("Player")!=null)
        EventCenter.GetInstance().EventTrigger<bool>("SetPlayerMove",canMove);
    }

    void OnClickStartGame()
    {
        StartNewRun();
    }

    /// <summary>
    /// 开启新的一局：清档、重置选择状态、进入角色选择（或跳过）。
    /// 主菜单"新游戏"按钮与结算面板"新游戏"按钮共用。
    /// </summary>
    public void StartNewRun()
    {
        // 开新局：清掉旧存档，避免续玩按钮误恢复到上一局
        SaveManager.GetOrCreateInstance().DeleteSave();

        // 重置游戏开始判定：必须重新完成角色选择和武器选择，游戏才会开始
        isCharacterSelected = false;
        isWeaponSelected = false;

        // 如果配置了角色选择面板，则先进入角色选择
        if (charChoosePanel != null)
        {
            HideAllPanels();
            SetPanel(charChoosePanel, true);

            // 确保 CharChoosePanel 上有 CharacterSelectUI 组件并已初始化
            CharacterSelectUI charSelectUI = charChoosePanel.GetComponent<CharacterSelectUI>();
            if (charSelectUI == null)
            {
                charSelectUI = charChoosePanel.AddComponent<CharacterSelectUI>();
            }
            charSelectUI.Initialize();
        }
        else
        {
            // 未配置角色选择面板：视为使用默认角色（CharacterSelectManager 默认值），跳过角色选择
            isCharacterSelected = true;
            ProceedToWeaponSelect();
        }
    }

    void OnClickNextWave()
    {

        HideAllPanels();
        EventCenter.GetInstance().EventTrigger("StartNextWave");


    }

    void OnClickRestartGame()
    {
        Debug.Log("UI上点击重新开始游戏");

        HideAllPanels();
        EventCenter.GetInstance().EventTrigger("ResetGame");
        EventCenter.GetInstance().EventTrigger("OnStartGame");


    }

    void OnWaveStarted(Stats_Wave waveData)
    {
        HideAllPanels();
        SetPanel(InGamePanel,true);
        // HUD（血条/经验条/金币）独立于 InGamePanel，战斗期间显示
        SetPanel(hudPanel, true);
    }

    void OnWaveEnded(Stats_Wave waveData)
    {
        SetPanel(testPanel, false);
        SetPanel(InGamePanel,false);

        // 最后一波打完直接结算胜利：不再进入升级选择与商店
        if (LevelManager.Instance != null && LevelManager.Instance.IsLastWave())
        {
            EventCenter.GetInstance().EventTrigger("OnLevelCompleted");
            return;
        }
        // HUD 保持显示：升级阶段与商店前的流程都需要血条/经验条/金币

        // 复刻原版流程：波次结束先处理升级选择（升几级弹几次 4 选 1），全部选完再进商店
        UpgradeManager upgradeManager = UpgradeManager.GetOrCreateInstance();
        if (upgradeManager != null && upgradeManager.HasPendingUpgrades)
        {
            // 开启升级阶段：重置刷新计数并抽 4 张卡
            upgradeManager.BeginUpgradePhase();
            EnsureUpgradePanel();
            if (upgradePanel != null)
            {
                // 面板 OnEnable 时会自动绑定卡片并填充本次抽取结果
                SetPanel(upgradePanel, true);
                SetPanel(statsPanel, true);//右侧属性面板与升级面板同时显示
                // 升级阶段开始：写一份"选增益中"的存档
                EventCenter.GetInstance().EventTrigger(SaveManager.UpgradePhaseEvent);
                return;
            }
            // 场景中找不到升级面板时兜底直接进商店，避免流程卡死
            Debug.LogError("MyUIManager：UpgradePanel 缺失，跳过升级选择直接进商店");
        }
        // 直接进商店：HUD 关掉
        OpenShopPanels();
    }

    /// <summary>
    /// 打开商店面板（战斗中/升级面板收起，商店与右侧属性面板显示），
    /// 并广播 ShopOpenedEvent 让 SaveManager 写入"商店阶段"存档。
    /// </summary>
    void OpenShopPanels()
    {
        SetPanel(hudPanel, false);
        SetPanel(upgradePanel, false);
        SetPanel(InGamePanel, false);
        SetPanel(shopPanel, true);
        SetPanel(statsPanel, true);
        EventCenter.GetInstance().EventTrigger(SaveManager.ShopOpenedEvent);
    }

    /// <summary>
    /// 读档恢复到商店阶段（SaveManager.ResumeShopEvent）：
    /// 重新准备本回合货架并打开商店，玩家继续购买或直接出发。
    /// </summary>
    void OnResumeShopStage()
    {
        HideAllPanels();
        if (ShopManager.Instance != null && LevelManager.Instance != null)
        {
            ShopManager.Instance.SetupShopForWave(LevelManager.Instance.GetCurrentWaveData());
        }
        OpenShopPanels();
    }

    /// <summary>
    /// 读档恢复到升级选增益阶段（SaveManager.ResumeUpgradeEvent）：
    /// 按存档里的剩余待选次数重新抽卡并打开展示，选完后照常进商店。
    /// </summary>
    void OnResumeUpgradeStage()
    {
        HideAllPanels();
        EnsureUpgradePanel();

        UpgradeManager upgradeManager = UpgradeManager.GetOrCreateInstance();
        if (upgradePanel != null && upgradeManager != null && upgradeManager.HasPendingUpgrades)
        {
            upgradeManager.BeginUpgradePhase();//重新抽 4 张卡
            SetPanel(hudPanel, true);//升级阶段血条/经验条/金币保持显示（与原流程一致）
            SetPanel(upgradePanel, true);
            SetPanel(statsPanel, true);
            return;
        }

        // 待选次数为 0 等异常情况：兜底直接进商店，避免流程卡死
        if (ShopManager.Instance != null && LevelManager.Instance != null)
        {
            ShopManager.Instance.SetupShopForWave(LevelManager.Instance.GetCurrentWaveData());
        }
        OpenShopPanels();
    }

    /// <summary>
    /// 升级全部选完（UpgradeManager.OffersFinishedEvent）：关闭升级面板与 HUD，并打开商店
    /// </summary>
    void OnUpgradeOffersFinished()
    {
        OpenShopPanels();
    }

    /// <summary>
    /// 定位场景中预先搭好的 UpgradePanel（Canvas 的直接子物体，默认隐藏）。
    /// transform.Find 可以找到未激活的物体；也可在 Inspector 里直接拖引用。
    /// </summary>
    void EnsureUpgradePanel()
    {
        if (upgradePanel == null) upgradePanel = FindCanvasChild("UpgradePanel");

        if (upgradePanel == null)
        {
            Debug.LogError("MyUIManager：场景 Canvas 下未找到 UpgradePanel（升级面板已改为场景搭建）");
        }
    }

    /// <summary>
    /// 在 Canvas 下按名字查找子物体（可以找到未激活的物体）
    /// </summary>
    GameObject FindCanvasChild(string childName)
    {
        GameObject canvasGO = GameObject.Find("Canvas");
        if (canvasGO == null) return null;

        Transform found = canvasGO.transform.Find(childName);
        return found != null ? found.gameObject : null;
    }

    void OnGameFailed()
    {
        // 失败结算：拉起结算面板（面板平时是 inactive 的）
        if (resultUI != null) resultUI.Show(false);
    }

    void OnLevelCompleted()
    {
        // 通关结算：拉起结算面板（面板平时是 inactive 的）
        if (resultUI != null) resultUI.Show(true);
    }

    /// <summary>
    /// 角色选择完成后由 CharacterSelectUI 调用。
    /// 由本类统一判定游戏开始：角色与武器都选择完成后，才会触发 OnStartGame。
    /// </summary>
    public void NotifyCharacterSelected()
    {
        isCharacterSelected = true;
        ProceedToWeaponSelect();
    }

    /// <summary>
    /// 武器选择完成后由 WeaponSelectUI 调用。
    /// 由本类统一判定游戏开始：角色与武器都选择完成后，才会触发 OnStartGame。
    /// </summary>
    public void NotifyWeaponSelected()
    {
        isWeaponSelected = true;
        TryBeginGame();
    }

    /// <summary>
    /// 进入武器选择阶段。
    /// 若未配置武器选择面板，则视为跳过武器选择（沿用当前武器库）。
    /// </summary>
    void ProceedToWeaponSelect()
    {
        if (weaponSelectPanel != null)
        {
            HideAllPanels();
            SetPanel(weaponSelectPanel, true);

            // 确保 WeaponSelectPanel 上有 WeaponSelectUI 组件并已初始化
            WeaponSelectUI weaponSelectUI = weaponSelectPanel.GetComponent<WeaponSelectUI>();
            if (weaponSelectUI == null)
            {
                weaponSelectUI = weaponSelectPanel.AddComponent<WeaponSelectUI>();
            }
            weaponSelectUI.Initialize();
        }
        else
        {
            // 未配置武器选择面板：视为跳过武器选择
            isWeaponSelected = true;
            TryBeginGame();
        }
    }

    /// <summary>
    /// 游戏开始判定：角色与武器都选择完成后，正式触发 OnStartGame 开始游戏
    /// </summary>
    void TryBeginGame()
    {
        if (!isCharacterSelected || !isWeaponSelected) return;

        HideAllPanels();
        EventCenter.GetInstance().EventTrigger("OnStartGame");
    }

    public void HideAllPanels()
    {
        SetPanel(testPanel, false);
        SetPanel(shopPanel, false);
        SetPanel(charChoosePanel, false);
        SetPanel(weaponSelectPanel, false);
        SetPanel(upgradePanel, false);
        SetPanel(statsPanel, false);
        SetPanel(hudPanel, false);
        // resultPanel（结算面板）不在这里统一关，由 GameResultPanelUI 完全掌控显隐
        // InGamePanel 仅在角色和武器都选择完成、第一波正式开始时（OnWaveStarted）才显示，选择阶段保持隐藏
        SetPanel(InGamePanel, false);
    }

    /// <summary>
    /// 返回主菜单（TestPanel）：关闭所有游戏面板，只留主菜单。
    /// 由暂停菜单的"返回主菜单/结束本轮游戏"调用。
    /// </summary>
    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        HideAllPanels();
        SetPanel(testPanel, true);
        UpdateContinueButtonVisibility();
    }

    /// <summary>
    /// 点击"继续游戏"：从存档恢复对局进度（角色/武器/道具/金钱/经验/波次）。
    /// 恢复成功后 LoadAndContinue 内部会触发 OnWaveStarted，由该事件完成面板切换。
    /// </summary>
    void OnClickContinueGame()
    {
        SaveManager saveManager = SaveManager.GetOrCreateInstance();
        if (saveManager == null || !saveManager.HasSave()) return;

        // 存档里已有角色和武器，跳过选择流程
        isCharacterSelected = true;
        isWeaponSelected = true;

        if (!saveManager.LoadAndContinue())
        {
            // 坏档等恢复失败：删掉坏档并留在主菜单
            isCharacterSelected = false;
            isWeaponSelected = false;
            saveManager.DeleteSave();
            UpdateContinueButtonVisibility();
        }
    }

    /// <summary>
    /// 按是否存在存档显示/隐藏"继续游戏"按钮
    /// </summary>
    void UpdateContinueButtonVisibility()
    {
        if (continueGameBtn == null) return;
        SaveManager saveManager = SaveManager.GetOrCreateInstance();
        continueGameBtn.gameObject.SetActive(saveManager != null && saveManager.HasSave());
    }

    /// <summary>
    /// 退出游戏：编辑器里停止 Play，打包后关闭程序
    /// </summary>
    void OnClickQuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void SetPanel(GameObject panel, bool active)
    {
        if (panel != null)
            panel.SetActive(active);
    }

    // 调试 Update 用（当前未在 Update 中调用）
    private void HandleDebugKeys()
    {
        // 1. 立即进入下一波
        if (Input.GetKeyDown(KeyCode.N))
        {
            LevelManager.Instance.StartNextWave();
        }

        // 2. 直接胜利/结束当前波
        if (Input.GetKeyDown(KeyCode.M))
        {
            LevelManager.Instance.EndCurrentWave();
        }

        // 3. 触发游戏失败
        if (Input.GetKeyDown(KeyCode.G))
        {
            LevelManager.Instance.TriggerGameFailed();
        }

        // 4. 清空场景敌怪
        if (Input.GetKeyDown(KeyCode.C))
        {
            EnemyManager.Instance.ClearAllEnemies();
        }

        // 5. 手动刷一只怪
        if (Input.GetKeyDown(KeyCode.Space))
        {
            // 自行填入一个 enemyID
            //EnemyManager.Instance.DebugSpawnEnemy("baby_alien");
        }

        // 6. 重置游戏状态
        if (Input.GetKeyDown(KeyCode.R))
        {
            LevelManager.Instance.ResetGame();
            LevelManager.Instance.OnStartGame();
        }

        // 7. 无敌/加血
        if (Input.GetKeyDown(KeyCode.H))
        {
            // PlayerController 中处理血量相关

        }

        // 8. 加金币/道具/等级
        if (Input.GetKeyDown(KeyCode.K))
        {
            // UIManager 中处理奖励
            //UIManager.Instance.GenerateRandomReward();
        }
    }

    void ChangeHealthBar()
    {
        var playerHealthInfo = player.GetPlayerHealthInfo();

        // 红色主血条：值没变就不写，fillAmount 每次写入都会让该 Image 变脏
        float ratio = playerHealthInfo.maxHealth > 0f
            ? Mathf.Clamp01(playerHealthInfo.currentHealth / playerHealthInfo.maxHealth)
            : 0f;
        if (!Mathf.Approximately(BloodImageRed.fillAmount, ratio))
            BloodImageRed.fillAmount = ratio;

        //血量文本只显示整数：向上取整，避免残血时一直显示 0 看起来像已经死了
        int healthShown = Mathf.CeilToInt(playerHealthInfo.currentHealth);
        int maxHealthShown = Mathf.RoundToInt(playerHealthInfo.maxHealth);
        if (healthShown != lastHealthShown || maxHealthShown != lastMaxHealthShown)
        {
            lastHealthShown = healthShown;
            lastMaxHealthShown = maxHealthShown;
            BloodText.text = healthShown + "/" + maxHealthShown;
        }

        // 白色跟随层：逼近目标后直接吸附到目标值。
        // 原来一直 Lerp 会让 fillAmount 每帧都有微小变化，导致整块 Canvas 每帧重建。
        float white = Mathf.Lerp(BloodImageWhite.fillAmount, ratio, Time.deltaTime * 5f);
        if (Mathf.Abs(white - ratio) < 0.002f) white = ratio;
        if (!Mathf.Approximately(BloodImageWhite.fillAmount, white))
            BloodImageWhite.fillAmount = white;
    }

    void ChangeXPBar()
    {
        if (XPFillImage == null) return;

        // XP 进度由 OnXPChanged 事件驱动更新 fillAmount；这里只负责平滑过渡白色跟随层
        if (XPBackgroundImage != null)
        {
            float target = XPFillImage.fillAmount;
            float white = Mathf.Lerp(XPBackgroundImage.fillAmount, target, Time.deltaTime * 5f);
            if (Mathf.Abs(white - target) < 0.002f) white = target;
            if (!Mathf.Approximately(XPBackgroundImage.fillAmount, white))
                XPBackgroundImage.fillAmount = white;
        }
    }

    /// <summary>
    /// 经验变化事件回调：更新经验条 fillAmount
    /// </summary>
    void OnXPChanged(float currentXP, float xpNeeded)
    {
        if (XPFillImage == null) return;

        float ratio = xpNeeded > 0f ? Mathf.Clamp01(currentXP / xpNeeded) : 0f;
        XPFillImage.fillAmount = ratio;
    }

    /// <summary>
    /// 等级变化事件回调：更新等级文字
    /// </summary>
    void OnLevelChanged(int newLevel)
    {
        if (LevelText != null)
        {
            LevelText.text = $"Lv.{newLevel}";
        }
    }
}
