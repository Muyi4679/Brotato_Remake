using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 结算面板：面板在场景中默认 inactive，由 MyUIManager 监听 GameFailed / OnLevelCompleted 后调用 Show 拉起。
/// 显示胜利/失败标题 + 本局统计（波次/金币/等级/生命）+ 三个按钮：
///   重新开始（胜利时为"重试"，从刚刚这一波开头重打）、新游戏、返回主菜单。
/// 按钮通过 transform.Find 自动查找子物体，无需手动拖引用。
/// 注意：物体一开始是隐藏的，Awake 不会执行，所以绑定放在首次 Show 时做。
/// </summary>
public class GameResultPanelUI : MonoBehaviour
{
    const string TitleName = "TitleText";
    const string StatsName = "StatsText";
    const string MainMenuBtnName = "MainMenuBtn";
    const string NewGameBtnName = "NewGameBtn";
    // 场景里沿用 ContinueBtn 这个节点名，现在作为"重新开始 / 重试"按钮使用
    const string RestartBtnName = "ContinueBtn";

    Button mainMenuBtn;
    Button newGameBtn;
    Button restartBtn;//重开当前这一波
    Text restartText;
    Text titleText;
    Text statsText;

    bool isBound;//子物体是否已绑定
    bool isWin;//当前结算面板是否展示胜利（胜利后存档暂不删除，等玩家选返回主菜单/新游戏再处理）

    void Awake()
    {
        BindChildReferences();
    }

    void OnDestroy()
    {
        if (mainMenuBtn != null) mainMenuBtn.onClick.RemoveListener(OnClickMainMenu);
        if (newGameBtn != null) newGameBtn.onClick.RemoveListener(OnClickNewGame);
        if (restartBtn != null) restartBtn.onClick.RemoveListener(OnClickRestart);
    }

    /// <summary>
    /// 查找并绑定子物体与按钮事件（幂等，首次 Show / Awake 时执行一次）。
    /// </summary>
    void BindChildReferences()
    {
        if (isBound) return;
        isBound = true;

        Transform root = transform;

        titleText = root.Find(TitleName)?.GetComponent<Text>();
        statsText = root.Find(StatsName)?.GetComponent<Text>();
        mainMenuBtn = root.Find(MainMenuBtnName)?.GetComponent<Button>();
        newGameBtn = root.Find(NewGameBtnName)?.GetComponent<Button>();
        restartBtn = root.Find(RestartBtnName)?.GetComponent<Button>();
        if (restartBtn != null) restartText = restartBtn.GetComponentInChildren<Text>(true);

        if (mainMenuBtn != null) mainMenuBtn.onClick.AddListener(OnClickMainMenu);
        if (newGameBtn != null) newGameBtn.onClick.AddListener(OnClickNewGame);
        if (restartBtn != null) restartBtn.onClick.AddListener(OnClickRestart);
    }

    /// <summary>
    /// 显示结算面板：设置标题、统计、按钮显隐，并暂停时间让玩家看清内容。
    /// 面板默认 inactive，这里先激活（会触发 Awake）再做后续处理。
    /// </summary>
    public void Show(bool win)
    {
        gameObject.SetActive(true);
        BindChildReferences();

        isWin = win;
        Time.timeScale = 0f;

        if (titleText != null)
        {
            titleText.text = win ? "胜利！" : "失败...";
            titleText.color = win
                ? new Color(0.2f, 1f, 0.2f, 1f)//绿色
                : new Color(1f, 0.25f, 0.25f, 1f);//红色
        }

        if (statsText != null)
        {
            statsText.text = BuildStatsText();
        }

        if (restartBtn != null)
        {
            // 失败：重新开始；胜利：重试。两者都是从刚刚这一波开头重新打
            restartBtn.gameObject.SetActive(true);
            if (restartText != null) restartText.text = win ? "重试" : "重新开始";
        }

        // 让 MyUIManager 关掉除结算面板之外的所有游戏 UI
        MyUIManager ui = MyUIManager.Instance;
        if (ui != null) ui.HideAllPanels();
        gameObject.SetActive(true);
    }

    string BuildStatsText()
    {
        int wave = LevelManager.Instance != null ? LevelManager.Instance.GetCurrentWaveNumber() + 1 : 0;
        int money = MoneyManager.Instance != null ? MoneyManager.Instance.CurrentMoney : 0;
        int level = XPManager.Instance != null ? XPManager.Instance.CurrentLevel : 0;

        Player player = GameObject.Find("Player") != null ? GameObject.Find("Player").GetComponent<Player>() : null;
        float health = player != null ? player.currentHealth : 0f;
        float maxHealth = player != null && player.playerStats != null ? player.playerStats.maxHealth : 0f;

        return $"到达波次：{wave}\n剩余金币：{money}\n等级：{level}\n生命：{Mathf.Ceil(health)} / {Mathf.Ceil(maxHealth)}";
    }

    void OnClickMainMenu()
    {
        // 胜利后存档（正式档 + 备份）留到这一刻再清理；失败时保留存档，玩家仍可从主菜单"继续游戏"
        if (isWin) SaveManager.GetOrCreateInstance().DeleteSave();

        gameObject.SetActive(false);
        Time.timeScale = 1f;
        if (MyUIManager.Instance != null) MyUIManager.Instance.ReturnToMainMenu();
    }

    void OnClickNewGame()
    {
        gameObject.SetActive(false);
        Time.timeScale = 1f;
        MyUIManager ui = MyUIManager.Instance;
        if (ui != null) ui.StartNewRun();
    }

    void OnClickRestart()
    {
        gameObject.SetActive(false);
        Time.timeScale = 1f;

        // 用"出发"时留下的备份覆盖正式存档，让这一局能以出发前的状态继续挑战
        SaveManager.GetOrCreateInstance().RestoreBackup();

        MyUIManager ui = MyUIManager.Instance;
        if (ui != null)
        {
            ui.RestartCurrentWave();
        }
        else if (LevelManager.Instance != null)
        {
            LevelManager.Instance.RestartCurrentWave();
        }
    }
}
