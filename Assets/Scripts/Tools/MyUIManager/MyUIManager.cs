using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MyUIManager : MonoBehaviour
{
    public static MyUIManager Instance;

    [Header("���")]
    public GameObject testPanel;// �������
    public GameObject shopPanel;//�̵����
    public GameObject InGamePanel;//游戏中UI面板
    public GameObject charChoosePanel;//角色选择面板
    public GameObject weaponSelectPanel;//武器选择面板

    //public GameObject gameFailedPanel;// 游戏失败面板

    [Header("��ť")]
    public Button startGameBtn;

    [Header("Ѫ��")]
    [SerializeField] Text BloodText;
    [SerializeField] Image BloodImageRed;
    [SerializeField] Image BloodImageWhite;

    Player player;

    // 游戏开始判定：角色选择与武器选择都完成后，游戏才会正式开始（触发 OnStartGame）
    private bool isCharacterSelected = false;//是否已完成角色选择
    private bool isWeaponSelected = false;//是否已完成武器选择

    private void Awake()
    {
        if (Instance == null)
        { Instance = this; } 
        else
        { Destroy(gameObject); }
        player = GameObject.Find("Player").GetComponent<Player>();
    }

    private void OnEnable()
    {
        if (startGameBtn != null) startGameBtn.onClick.AddListener(OnClickStartGame);
        //if (nextWaveBtn != null) nextWaveBtn.onClick.AddListener(OnClickNextWave);
        //if (restartGameBtn != null) restartGameBtn.onClick.AddListener(OnClickRestartGame);

        EventCenter.GetInstance().AddEventListener("GameFailed", OnGameFailed);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
    }

    private void OnDisable()
    {
        if (startGameBtn != null) startGameBtn.onClick.RemoveListener(OnClickStartGame);
        //if (nextWaveBtn != null) nextWaveBtn.onClick.RemoveListener(OnClickNextWave);
        //if (restartGameBtn != null) restartGameBtn.onClick.RemoveListener(OnClickRestartGame);

        EventCenter.GetInstance().RemoveEventListener("GameFailed", OnGameFailed);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);

    }

    private void Update()
    {
        //HandleDebugKeys();
        if (LevelManager.Instance.IsWaveActive()) 
        {
            ChangeHealthBar();
        }
    }

    void SetPlayerMove(bool canMove)
    {
        if(GameObject.Find("Player")!=null)
        EventCenter.GetInstance().EventTrigger<bool>("SetPlayerMove",canMove);
    }

    void OnClickStartGame()
    {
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
        Debug.Log("UI�����¿�ʼ��Ϸ");

        HideAllPanels();
        EventCenter.GetInstance().EventTrigger("ResetGame");
        EventCenter.GetInstance().EventTrigger("OnStartGame");

        
    }

    void OnWaveStarted(Stats_Wave waveData)
    {
        HideAllPanels();
        SetPanel(InGamePanel,true);
    }

    void OnWaveEnded(Stats_Wave waveData)
    {
        SetPanel(testPanel, false);
        SetPanel(shopPanel, true);
        SetPanel(InGamePanel,false);
    }

    void OnGameFailed()
    {
        //ShowGameOverPanel();
        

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

    void HideAllPanels()
    {
        SetPanel(testPanel, false);
        SetPanel(shopPanel, false);
        SetPanel(charChoosePanel, false);
        SetPanel(weaponSelectPanel, false);
        // InGamePanel 仅在角色和武器都选择完成、第一波正式开始时（OnWaveStarted）才显示，选择阶段保持隐藏
        SetPanel(InGamePanel, false);
    }

    void SetPanel(GameObject panel, bool active)
    {
        if (panel != null)
            panel.SetActive(active);
    }

    // ���� Update ��
    private void HandleDebugKeys()
    {
        // 1. ������һ��
        if (Input.GetKeyDown(KeyCode.N))
        {
            LevelManager.Instance.StartNextWave();
        }

        // 2. ֱ��ʤ��/������ǰ��
        if (Input.GetKeyDown(KeyCode.M))
        {
            LevelManager.Instance.EndCurrentWave();
        }

        // 3. ������Ϸʧ��
        if (Input.GetKeyDown(KeyCode.G))
        {
            LevelManager.Instance.TriggerGameFailed();
        }

        // 4. ������й���
        if (Input.GetKeyDown(KeyCode.C))
        {
            EnemyManager.Instance.ClearAllEnemies();
        }

        // 5. ����ˢһֻ��
        if (Input.GetKeyDown(KeyCode.Space))
        {
            // �Լ���һ�� enemyID
            //EnemyManager.Instance.DebugSpawnEnemy("baby_alien");
        }

        // 6. ������Ϸ����
        if (Input.GetKeyDown(KeyCode.R))
        {
            LevelManager.Instance.ResetGame();
            LevelManager.Instance.OnStartGame();
        }

        // 7. �޵�/��Ѫ
        if (Input.GetKeyDown(KeyCode.H))
        {
            // PlayerController ��Ӹ���Ѫ����
            
        }

        // 8. �ӽ��/����/�ȼ�
        if (Input.GetKeyDown(KeyCode.K))
        {
            // UIManager ����ý���
            //UIManager.Instance.GenerateRandomReward();
        }
    }

    void ChangeHealthBar() 
    {
        var playerHealthInfo= player.GetPlayerHealthInfo();
        BloodImageRed.fillAmount=playerHealthInfo.currentHealth/playerHealthInfo.maxHealth;
        BloodText.text = $"{playerHealthInfo.currentHealth}/{playerHealthInfo.maxHealth}";
        BloodImageWhite.fillAmount = Mathf.Lerp(BloodImageWhite.fillAmount,BloodImageRed.fillAmount,Time.deltaTime*5f);
    }
}
