using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 对局存档管理器：用 JSON 文件把一局游戏的进度持久化到磁盘。
/// 1. 存档时机：开局一帧后（本局起点）+ 升级选增益阶段开始时/每次选完 + 每次打开商店时 + 商店内购买/合成/卖出后；
///    战斗中途不存档，战斗阶段沿用上一波结束时写下的商店/升级存档
/// 2. 读档阶段：战斗中退出 → 回到该波开始前的商店；商店退出 → 回到商店；选增益退出 → 回到选增益；
/// 3. 删除时机：新游戏开始 / 暂停菜单"结束对局" / 胜利结算面板选"返回主菜单"——死亡与胜利当下都保留存档可重试；
/// 4. 续玩入口：MyUIManager 主菜单"继续游戏"按钮调用 LoadAndContinue()；
/// 5. 引用型资产按名字存储，读档时从 Resources 按名找回（资产改名会跳过该条目而不是崩档）。
/// 本管理器不依赖场景引用，由 MyUIManager 在初始化时 GetOrCreateInstance() 懒创建。
/// </summary>
public class SaveManager : MonoBaseManager<SaveManager>
{
    const string SaveFileName = "run_save.json";
    /// <summary>出发备份：玩家点"出发"时把正式存档复制一份，重试/重新开始时再复制回去</summary>
    const string BackupFileName = "run_save_backup.json";

    /// <summary>商品 SO 资源路径（与 ShopManager / WeaponSelectManager 保持一致）</summary>
    const string GoodsResourcesPath = "ScriptableObject/Goods";

    /// <summary>商店面板打开事件：由 MyUIManager 在真正展示商店时触发，用于商店阶段存档</summary>
    public const string ShopOpenedEvent = "OnShopOpened";

    /// <summary>升级选增益阶段开始/选完一次事件：由 MyUIManager / UpgradeManager 触发，用于升级阶段存档</summary>
    public const string UpgradePhaseEvent = "OnUpgradePhaseStarted";

    /// <summary>读档恢复到商店阶段事件：由本类在 LoadAndContinue 中触发，MyUIManager 负责展示商店</summary>
    public const string ResumeShopEvent = "OnResumeShopStage";

    /// <summary>读档恢复到升级选增益阶段事件：由本类在 LoadAndContinue 中触发，MyUIManager 负责展示升级面板</summary>
    public const string ResumeUpgradeEvent = "OnResumeUpgradeStage";

    // 注意：波次开始/中途都**不**存档 —— 战斗中退出的语义是"回到该波开始前的商店"，
    // 所以战斗阶段始终沿用上一波结束时写下的商店/升级存档，避免把半途的金钱/血量写进存档

    static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);
    static string BackupPath => Path.Combine(Application.persistentDataPath, BackupFileName);

    // 读档时暂存的商店货架数据：等商店第一次弹出时由 ShopManager 取走并还原
    RunSaveData shopRestoreData;

    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener("OnStartGame", OnNewRunStarted);
        EventCenter.GetInstance().AddEventListener(ShopOpenedEvent, OnShopOpened);
        EventCenter.GetInstance().AddEventListener(UpgradePhaseEvent, OnUpgradePhaseStarted);
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener("OnStartGame", OnNewRunStarted);
        EventCenter.GetInstance().RemoveEventListener(ShopOpenedEvent, OnShopOpened);
        EventCenter.GetInstance().RemoveEventListener(UpgradePhaseEvent, OnUpgradePhaseStarted);
    }

    void OnNewRunStarted()
    {
        // 新开一局：丢掉上一局残留的商店还原数据，避免新局第一次进商店被旧货架覆盖
        shopRestoreData = null;
        // 开局瞬间 Player 可能还没用新角色完成重置（事件顺序不可控），延后一帧再存本局起点
        StartCoroutine(SaveAtRunStart());
    }

    /// <summary>
    /// 新局起点存档：等一帧，确保 Player 已用新角色完成重置，再写入"第 1 波"的存档
    /// </summary>
    System.Collections.IEnumerator SaveAtRunStart()
    {
        yield return null;
        SaveGame(RunSaveData.PhaseWave);
    }

    /// <summary>
    /// 商店打开：此时波次已结算完，是商店阶段最干净的存档点。
    /// 延后一帧再存，避免和同一事件里发放波次奖励的监听器抢执行顺序（MoneyManager 也监听 OnWaveEnded）
    /// </summary>
    void OnShopOpened()
    {
        SaveNextFrame(RunSaveData.PhaseShop);
    }

    /// <summary>
    /// 升级选增益阶段开始或选完一次：记录已应用的加成与剩余待选次数（同样延后一帧，等波次奖励入账）
    /// </summary>
    void OnUpgradePhaseStarted()
    {
        SaveNextFrame(RunSaveData.PhaseUpgrade);
    }

    void SaveNextFrame(int phase)
    {
        if (isActiveAndEnabled) StartCoroutine(SaveNextFrameRoutine(phase));
    }

    System.Collections.IEnumerator SaveNextFrameRoutine(int phase)
    {
        yield return null;
        SaveGame(phase);
    }

    #region 存 / 删 / 查

    public bool HasSave()
    {
        return File.Exists(SavePath);
    }

    public void DeleteSave()
    {
        try
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            if (File.Exists(BackupPath)) File.Delete(BackupPath);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveManager：删除存档失败 {e.Message}");
        }
    }

    /// <summary>
    /// 出发备份：玩家点"出发"进入战斗前，把当前正式存档复制一份到备份文件。
    /// 之后无论战斗中怎么打，备份都停留在出发那一刻。
    /// </summary>
    public bool BackupSave()
    {
        try
        {
            if (!File.Exists(SavePath)) return false;
            WriteBackupFile();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveManager：备份存档失败 {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 写备份的唯一入口：先删掉旧备份再复制，确保磁盘上任何时候最多只存在一份备份文件。
    /// </summary>
    void WriteBackupFile()
    {
        if (File.Exists(BackupPath)) File.Delete(BackupPath);
        File.Copy(SavePath, BackupPath);
    }

    /// <summary>
    /// 还原出发备份：结算面板"重试 / 重新开始"时调用，把备份复制回正式存档，
    /// 让这一局能以出发前的状态继续挑战（备份不存在或已随通关删除时不做任何事）。
    /// </summary>
    public bool RestoreBackup()
    {
        try
        {
            if (File.Exists(BackupPath))
            {
                // 备份 → 正式存档
                File.Copy(BackupPath, SavePath, true);
            }
            else if (File.Exists(SavePath))
            {
                // 备份已不存在（例如刚通关被清档）：就用当前正式存档补一份，正式存档保持不变
            }
            else
            {
                return false;
            }

            // 还原后再留一份新的备份（同样先删旧备份再写），保持"正式 + 备份"两份始终存在，下一次重试还能继续用
            WriteBackupFile();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveManager：还原存档失败 {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 商店内的操作（购买/合成/卖出）后调用：此时必然处于商店阶段，直接按商店阶段存档。
    /// 若处于战斗中（例如暂停面板里卖武器）则跳过，避免把半途状态写进存档。
    /// </summary>
    public void SaveGame()
    {
        if (LevelManager.Instance != null && LevelManager.Instance.IsWaveActive()) return;
        SaveGame(RunSaveData.PhaseShop);
    }

    /// <summary>
    /// 把当前对局状态写入存档
    /// </summary>
    /// <param name="phase">存档所处阶段（RunSaveData.PhaseWave / PhaseShop / PhaseUpgrade）</param>
    public void SaveGame(int phase)
    {
        // 战斗中拾取的金钱只是内存里的临时值：除了开局那张"本波重开"存档，
        // 其他阶段都不在战斗过程中落盘，等波次结算（进升级/进商店）后再写
        if (phase != RunSaveData.PhaseWave
            && LevelManager.Instance != null
            && LevelManager.Instance.IsWaveActive()) return;

        Player player = GameObject.Find("Player")?.GetComponent<Player>();
        if (player == null || player.playerStats == null)
        {
            Debug.LogWarning("SaveManager：玩家未初始化，本次不存档");
            return;
        }
        if (LevelManager.Instance == null) return;

        RunSaveData data = new RunSaveData();
        data.phase = phase;
        data.saveTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        data.waveNumber = LevelManager.Instance.GetCurrentWaveNumber();
        data.characterID = player.playerStats.StatID;
        data.currentHealth = player.currentHealth;

        if (MoneyManager.Instance != null) data.money = MoneyManager.Instance.CurrentMoney;
        if (XPManager.Instance != null)
        {
            data.level = XPManager.Instance.CurrentLevel;
            data.xp = XPManager.Instance.CurrentXP;
        }
        if (UpgradeManager.Instance != null) data.pendingUpgrades = UpgradeManager.Instance.PendingUpgradeCount;

        foreach (Stats_ItemGoods item in player.OwnedItems)
        {
            if (item != null) data.itemNames.Add(item.name);
        }

        if (WeaponManager.Instance != null)
        {
            for (int i = 0; i < 6; i++)
            {
                GameObject weaponPrefab = WeaponManager.Instance.GetWeaponInSlot(i);
                if (weaponPrefab == null) continue;

                WeaponSaveEntry entry = new WeaponSaveEntry();
                entry.slotIndex = i;
                // 商品数据缺失时退而存武器预制体名，读档时两种名字都会尝试匹配
                Stats_Goods goods = WeaponManager.Instance.GetWeaponGoodsInSlot(i);
                entry.goodsName = goods != null ? goods.name : weaponPrefab.name;
                entry.tier = WeaponManager.Instance.GetWeaponTier(i);
                data.weapons.Add(entry);
            }
        }

        foreach (var pair in player.AccumulatedUpgrades)
        {
            data.upgrades.Add(new UpgradeSaveEntry { statType = pair.Key.ToString(), value = pair.Value });
        }

        // 商店货架快照：商品/档位/锁定/已售状态（仅商店阶段有意义）
        if (ShopManager.Instance != null)
        {
            ShopManager.Instance.WriteShopSaveData(data);
        }

        WriteSaveFile(data);
    }

    /// <summary>
    /// 取走读档时暂存的商店货架数据（只返回一次，返回后即清空）。
    /// 商店面板第一次弹出时由 ShopManager 调用，用来把货架还原成存档时的样子。
    /// </summary>
    public RunSaveData TakeShopRestoreData()
    {
        RunSaveData data = shopRestoreData;
        shopRestoreData = null;
        return data;
    }

    #endregion

    #region 读档续玩

    /// <summary>
    /// 读取存档并恢复整局状态，恢复成功返回 true。
    /// 调用方（主菜单"继续游戏"按钮）负责切换 UI 面板。
    /// </summary>
    public bool LoadAndContinue()
    {
        RunSaveData data = ReadSaveFile();
        if (data == null) return false;

        // 暂存整份存档：等商店面板真正弹出时再还原货架（此时 SetupShopForWave 已经把本次波次信息准备好）
        shopRestoreData = data;

        Player player = GameObject.Find("Player")?.GetComponent<Player>();
        if (player == null)
        {
            Debug.LogError("SaveManager：找不到 Player 物体，无法恢复存档");
            return false;
        }

        Stats_Player character = CharacterDataManager.Instance.GetCharacterDataByID(data.characterID) as Stats_Player;
        if (character == null)
        {
            Debug.LogError($"SaveManager：找不到角色 {data.characterID}，存档无法恢复");
            return false;
        }
        if (LevelManager.Instance == null)
        {
            Debug.LogError("SaveManager：找不到 LevelManager，存档无法恢复");
            return false;
        }

        // 1. 先重置本局运行状态（OnGameReset 会把金钱/经验清零、玩家归位），恢复动作必须放在它之后。
        //    重置与恢复等级都会广播 OnLevelChanged，这里先屏蔽升级管理器的结算，避免误加待选次数与最大生命
        UpgradeManager upgradeManager = UpgradeManager.GetOrCreateInstance();
        if (upgradeManager != null) upgradeManager.SetSuppressLevelChanged(true);

        if (LevelManager.Instance != null) LevelManager.Instance.ResetGame();

        // 2. 角色 + 道具 + 累计升级 + 血量（RestoreState 内部会重放全部属性加成）
        player.RestoreState(character, FindItems(data.itemNames), ParseUpgrades(data.upgrades), data.currentHealth);

        // 3. 武器槽
        if (WeaponManager.Instance != null)
        {
            WeaponManager.Instance.ClearAllWeapons();
            RestoreWeapons(data.weapons);
        }

        // 4. 金钱 5. 经验等级
        if (MoneyManager.Instance != null) MoneyManager.Instance.RestoreMoney(data.money);
        if (XPManager.Instance != null) XPManager.Instance.RestoreState(data.level, data.xp);

        // 用存档里的待选次数覆盖读档过程中产生的数值，并解除等级变化屏蔽
        if (upgradeManager != null)
        {
            upgradeManager.RestorePendingUpgrades(data.pendingUpgrades);
            upgradeManager.SetSuppressLevelChanged(false);
        }

        // 6. 进入存档阶段
        int phase = data.phase;
        if (phase == RunSaveData.PhaseShop)
        {
            // 商店存档：回到同一商店
            if (!LevelManager.Instance.ResumeWaveEndedState(data.waveNumber))
            {
                LevelManager.Instance.StartWave(data.waveNumber);
                return true;
            }
            EventCenter.GetInstance().EventTrigger(ResumeShopEvent);
            Debug.Log($"SaveManager：已回到第 {data.waveNumber + 1} 波的商店阶段（存档时间 {data.saveTime}）");
        }
        else if (phase == RunSaveData.PhaseUpgrade)
        {
            // 升级存档：回到同一波的选增益阶段
            if (!LevelManager.Instance.ResumeWaveEndedState(data.waveNumber))
            {
                LevelManager.Instance.StartWave(data.waveNumber);
                return true;
            }
            EventCenter.GetInstance().EventTrigger(ResumeUpgradeEvent);
            Debug.Log($"SaveManager：已回到第 {data.waveNumber + 1} 波的选增益阶段，剩余 {data.pendingUpgrades} 次（存档时间 {data.saveTime}）");
        }
        else if (data.waveNumber > 0)
        {
            // 战斗中存档：回到该波开始前的商店（上一波结束后的商店）
            int shopWaveNumber = data.waveNumber - 1;
            if (!LevelManager.Instance.ResumeWaveEndedState(shopWaveNumber))
            {
                LevelManager.Instance.StartWave(data.waveNumber);
                return true;
            }
            EventCenter.GetInstance().EventTrigger(ResumeShopEvent);
            Debug.Log($"SaveManager：战斗中退出，已回到第 {shopWaveNumber + 1} 波结束后的商店阶段（存档时间 {data.saveTime}）");
        }
        else
        {
            // 第一波战斗中退出：还没有商店可回，从本局起点重新开始这一波
            LevelManager.Instance.StartWave(data.waveNumber);
            Debug.Log($"SaveManager：已从第 1 波开始重新继续（存档时间 {data.saveTime}）");
        }
        return true;
    }

    List<Stats_ItemGoods> FindItems(List<string> itemNames)
    {
        List<Stats_ItemGoods> result = new List<Stats_ItemGoods>();
        if (itemNames == null || itemNames.Count == 0) return result;

        Stats_ItemGoods[] all = Resources.LoadAll<Stats_ItemGoods>(GoodsResourcesPath);
        foreach (string itemName in itemNames)
        {
            Stats_ItemGoods found = null;
            foreach (Stats_ItemGoods item in all)
            {
                if (item != null && item.name == itemName) { found = item; break; }
            }
            if (found != null) result.Add(found);
            else Debug.LogWarning($"SaveManager：找不到道具资产 {itemName}，已跳过");
        }
        return result;
    }

    void RestoreWeapons(List<WeaponSaveEntry> weapons)
    {
        if (weapons == null) return;

        Stats_WeaponGoods[] all = Resources.LoadAll<Stats_WeaponGoods>(GoodsResourcesPath);
        foreach (WeaponSaveEntry entry in weapons)
        {
            if (entry == null) continue;

            // 依次按"商品名"和"武器预制体名"匹配（存档时哪种可写就写了哪种）
            Stats_WeaponGoods found = null;
            foreach (Stats_WeaponGoods goods in all)
            {
                if (goods == null) continue;
                if (goods.name == entry.goodsName ||
                    (goods.goodsGameObject != null && goods.goodsGameObject.name == entry.goodsName))
                {
                    found = goods;
                    break;
                }
            }

            if (found == null || found.goodsGameObject == null)
            {
                Debug.LogWarning($"SaveManager：找不到武器 {entry.goodsName}，已跳过");
                continue;
            }

            WeaponManager.Instance.AddWeapon(entry.slotIndex, found.goodsGameObject, found, entry.tier);
        }
    }

    static Dictionary<UpgradeStatType, float> ParseUpgrades(List<UpgradeSaveEntry> entries)
    {
        Dictionary<UpgradeStatType, float> result = new Dictionary<UpgradeStatType, float>();
        if (entries == null) return result;

        foreach (UpgradeSaveEntry entry in entries)
        {
            if (entry == null) continue;
            if (Enum.TryParse(entry.statType, out UpgradeStatType type))
            {
                result[type] = entry.value;
            }
            else
            {
                Debug.LogWarning($"SaveManager：无法解析升级属性 {entry.statType}，已跳过");
            }
        }
        return result;
    }

    #endregion

    #region 文件读写

    void WriteSaveFile(RunSaveData data)
    {
        try
        {
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(SavePath, json);
        }
        catch (Exception e)
        {
            Debug.LogError($"SaveManager：写入存档失败 {e.Message}");
        }
    }

    RunSaveData ReadSaveFile()
    {
        try
        {
            if (!File.Exists(SavePath)) return null;
            string json = File.ReadAllText(SavePath);
            RunSaveData data = JsonUtility.FromJson<RunSaveData>(json);
            if (data == null)
            {
                Debug.LogWarning("SaveManager：存档内容为空或格式非法");
            }
            return data;
        }
        catch (Exception e)
        {
            Debug.LogError($"SaveManager：读取存档失败 {e.Message}");
            return null;
        }
    }

    #endregion
}
