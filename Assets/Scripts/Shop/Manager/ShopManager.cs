using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ShopManager : MonoBaseManager<ShopManager>
{
    [Header("商店设置")]
    public List<Stats_Goods> allGoodsPool; // 所有商品池
    public int refreshCount = 4; //一次刷新几个
    public int refreshPrice = 10; //刷新价格（兜底默认值，实际以每波 Stats_Wave.shopRefreshPrice 为准）

    [Header("角色商品")]
    [Tooltip("商店每次刷新时出现一张角色商品（购买后换人）的概率，0 表示永不出现")]
    [Range(0f, 1f)] public float characterGoodsChance = 0.3f;

    [Header("商品类型权重")]
    [Tooltip("武器类商品在货架随机中的权重，越大越容易刷出武器")]
    public float weaponGoodsWeight = 2f;
    [Tooltip("道具类商品在货架随机中的权重，越大越容易刷出道具")]
    public float itemGoodsWeight = 1f;

    [Header("商品池自动同步")]
    [Tooltip("Resources 下的商品目录。启动时会把该目录中所有武器类商品自动补进商品池，避免新增武器漏配后只能在开局选择出现、商店却永远刷不到")]
    public string goodsResourcesPath = "ScriptableObject/Goods";

    [Header("高级商品解锁（按波次）")]
    [Tooltip("从第几波结束开始，商店有机会刷出 II 级武器/道具")]
    public int tier2StartWave = 3;
    [Tooltip("从第几波结束开始，商店有机会刷出 III 级武器/道具")]
    public int tier3StartWave = 6;
    [Tooltip("从第几波结束开始，商店有机会刷出 IV 级武器/道具")]
    public int tier4StartWave = 10;

    int currentRefreshPrice = 10;//当前回合商店刷新一次实际需要的金钱（波次结束时从 Stats_Wave 读取）
    int currentWaveNumber;//当前商店对应的波次（第 N 波波次结束后的商店 = N），决定高级货出现概率

    [Header("引用")]
    public ShopSlot[] shopSlots; //商店槽位
    public GameObject shopPanel; //商店面板
    public Button RefreshButton;//刷新按钮
    public Button NextWaveButton;//进入下一波
    Text NextWaveText;//确认（出发）按钮上的文本
    Text RefreshText;//刷新按钮上的文本

    bool shopWasVisible;//上一帧商店面板是否可见（用于弹出瞬间刷新"出发(第N波)"）

    Color refreshOriginalColor = Color.white;//刷新文本的原始颜色（钱够时恢复）
    static readonly Color unableColor = Color.red;//金钱不足时文本显示的红色

    // 状态
    private List<Stats_Goods> currentShopGoods = new List<Stats_Goods>();//当前都刷新了什么商品
    private List<int> currentShopTiers = new List<int>();//与上面一一对应的商品档位（0=I 级，1=II 级……）
    private bool[] isSold;//显示某个商品的是否被购买了
    private List<Stats_Goods> characterGoodsPool = new List<Stats_Goods>();//角色商品池（不参与武器随机，单独按概率插入）

    private void OnEnable()
    {
        RefreshButton.onClick.AddListener(OnClickRefresh);
        NextWaveButton.onClick.AddListener(StartNextWave);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveEnded",OnWaveEnded);
        // 金钱变化时实时刷新两个按钮文本的颜色（钱不够时变红）
        EventCenter.GetInstance().AddEventListener<int>("OnMoneyChanged", OnMoneyChanged);
        // 商品槽点击购买时只广播购买请求，由本管理器统一处理扣费与上架
        EventCenter.GetInstance().AddEventListener<int>("RequestBuyGoods", BuyGoods);
    }

    private void OnDisable()
    {
        RefreshButton.onClick.RemoveListener(OnClickRefresh);
        NextWaveButton.onClick.RemoveListener(StartNextWave);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
        EventCenter.GetInstance().RemoveEventListener<int>("OnMoneyChanged", OnMoneyChanged);
        EventCenter.GetInstance().RemoveEventListener<int>("RequestBuyGoods", BuyGoods);
    }

    private void Start()
    {
        SyncGoodsPoolFromResources();
        RefreshShop();
        if (NextWaveButton != null)
        {
            EnsureNextWaveText();
        }
        else
        {
            Debug.LogError($"ShopManager:{NextWaveButton}为空,请检查！");
        }

        if (RefreshButton != null)
        {
            RefreshText = RefreshButton.GetComponentInChildren<Text>();
            if (RefreshText != null) refreshOriginalColor = RefreshText.color;
        }
        else
        {
            Debug.LogError($"ShopManager:{RefreshButton}为空,请检查！");
        }

        // 第一波结束前用 Inspector 上配置的兜底刷新价，并初始化刷新文本显示
        currentRefreshPrice = Mathf.Max(0, refreshPrice);
        UpdateRefreshText();

        // 开局金钱为 0，刷新文本初始即按"金钱不足"显示（确认文本任何时候都不变色）
        RefreshMoneyColors();

        // 先把"出发"按钮的文字补成正常波次显示，避免场景里的占位文字露出来
        RefreshNextWaveText();
    }

    /// <summary>
    /// 商店面板每次从隐藏变为显示时，重新同步一次"出发(第N波)"文字。
    /// 这样无论商店是被波次结束、读档恢复还是其他流程拉起，按钮都不会停留在占位文字上。
    /// </summary>
    void Update()
    {
        bool shopVisible = shopPanel != null && shopPanel.activeInHierarchy;
        if (shopVisible && !shopWasVisible)
        {
            RefreshNextWaveText();
            // 读档进入商店时，用存档里的货架覆盖刚随机出来的这一批
            TryRestoreShopFromSave();
        }
        shopWasVisible = shopVisible;
    }

    /// <summary>按当前关卡进度刷新"出发(第N波)"：已结束波次 + 2 就是下一波。</summary>
    public void RefreshNextWaveText()
    {
        int endedWaveNumber = 0;
        if (LevelManager.Instance != null)
        {
            Stats_Wave data = LevelManager.Instance.GetCurrentWaveData();
            endedWaveNumber = data != null ? data.waveNumber : LevelManager.Instance.GetCurrentWaveNumber();
        }
        UpdateNextWaveText(endedWaveNumber);
    }

    void UpdateNextWaveText(int endedWaveNumber)
    {
        EnsureNextWaveText();
        if (NextWaveText == null) return;
        NextWaveText.text = $"出发(第{endedWaveNumber + 2}波)";
    }

    /// <summary>
    /// 兜底绑定：按钮引用在场景里丢失或 Start 执行顺序异常时，也能重新取到子文本，
    /// 否则按钮会一直显示场景里写死的占位文字。
    /// </summary>
    void EnsureNextWaveText()
    {
        if (NextWaveText == null && NextWaveButton != null)
        {
            NextWaveText = NextWaveButton.GetComponentInChildren<Text>(true);
        }
    }

    /// <summary>
    /// 把 Resources 商品目录中所有武器商品补进商品池。
    /// 开局武器选择是按目录自动加载的，而商店历史上依赖 Inspector 手填 allGoodsPool：
    /// 漏填的武器就会变成"只能在开局选到、商店永远刷不到"。这里按同一目录自动补齐，两者永远一致。
    /// </summary>
    void SyncGoodsPoolFromResources()
    {
        if (allGoodsPool == null) allGoodsPool = new List<Stats_Goods>();

        Stats_Goods[] allGoods = Resources.LoadAll<Stats_Goods>(goodsResourcesPath);
        List<string> added = new List<string>();
        characterGoodsPool.Clear();
        List<string> characterAdded = new List<string>();
        foreach (Stats_Goods goods in allGoods)
        {
            if (goods == null) continue;

            if (goods.goodItemClass == ItemClass.Weapon)
            {
                if (goods.goodsGameObject == null) continue;//没有武器预制体，上架也买不到东西
                if (allGoodsPool.Contains(goods)) continue;

                allGoodsPool.Add(goods);
                added.Add(goods.goodsName);
            }
            else if (goods.goodItemClass == ItemClass.Item)
            {
                // 道具没有预制体，只要配置了图标与属性加成就可上架
                if (allGoodsPool.Contains(goods)) continue;

                allGoodsPool.Add(goods);
                added.Add(goods.goodsName);
            }
            else if (goods.goodItemClass == ItemClass.Character)
            {
                // 角色商品只需要配置对应角色的 StatID，不需要武器预制体
                Stats_CharacterGoods characterGoods = goods as Stats_CharacterGoods;
                if (characterGoods == null || string.IsNullOrEmpty(characterGoods.characterStatID)) continue;

                characterGoodsPool.Add(goods);
                characterAdded.Add(goods.goodsName);
            }
        }

        if (added.Count > 0)
        {
            Debug.Log($"ShopManager：商品池自动补齐 {added.Count} 件武器 → {string.Join("、", added)}");
        }
        if (characterAdded.Count > 0)
        {
            Debug.Log($"ShopManager：角色商品池加载 {characterAdded.Count} 个 → {string.Join("、", characterAdded)}");
        }
    }

    void OnMoneyChanged(int money)
    {
        RefreshMoneyColors(money);
    }

    // 刷新按钮文本固定显示"刷新:当前刷新价"
    void UpdateRefreshText()
    {
        if (RefreshText != null)
        {
            RefreshText.text = $"刷新:{currentRefreshPrice}";
        }
    }

    // 金钱变化时刷新：刷新按钮文本按当前刷新价单独判定；每个商品槽的购买按钮按各自商品价格单独判定
    void RefreshMoneyColors(int money = -1)
    {
        if (money < 0)
        {
            money = MoneyManager.Instance != null ? MoneyManager.Instance.CurrentMoney : 0;
        }

        // 刷新按钮：付不起本回合刷新费时变红（只改颜色，"刷新:X" 文本内容不动）
        if (RefreshText != null)
        {
            RefreshText.color = money < currentRefreshPrice ? unableColor : refreshOriginalColor;
        }

        // 每个商品槽：各自按本槽商品价格单独计算，互不影响（未激活的槽也要更新，保证回合结束/刷新后显示正确）
        foreach (ShopSlot slot in shopSlots)
        {
            if (slot != null)
            {
                slot.UpdateBuyAffordColor(money);
            }
        }
    }

    void OnWaveEnded(Stats_Wave currentWaveData)
    {
        SetupShopForWave(currentWaveData);
    }

    /// <summary>
    /// 进入商店并为本回合准备货架（波次结束与读档恢复到商店阶段共用）
    /// </summary>
    public void SetupShopForWave(Stats_Wave waveData)
    {
        if (waveData == null) return;

        UpdateNextWaveText(waveData.waveNumber);

        // waveNumber 是已结束波次的 0 基索引，+1 后表示"刚打完第几波"，作为高级货解锁依据
        currentWaveNumber = waveData.waveNumber + 1;

        // 本回合商店的刷新价格由该波 Stats_Wave 配置决定
        currentRefreshPrice = Mathf.Max(0, waveData.shopRefreshPrice);
        UpdateRefreshText();

        // 进入商店时直接换一批新商品：不保留上一回合的货架与已售标记
        RefreshShop();

        // 回合结束进入商店：重新判定刷新按钮与每个商品槽的金钱不足标红（战斗中拾取金钱时商店是隐藏的）
        RefreshMoneyColors();
    }

    public void RefreshShop()//刷新（内部调用：开局自动填充商店，不扣钱）
    {
        bool[] previousSold = isSold;
        isSold = new bool[refreshCount];

        // 保证货架长度与槽位数一致（商品池为空时对应格留空）
        while (currentShopGoods.Count < refreshCount) currentShopGoods.Add(null);
        while (currentShopGoods.Count > refreshCount) currentShopGoods.RemoveAt(currentShopGoods.Count - 1);
        // 档位列表与货架一一对应
        while (currentShopTiers.Count < refreshCount) currentShopTiers.Add(0);
        while (currentShopTiers.Count > refreshCount) currentShopTiers.RemoveAt(currentShopTiers.Count - 1);

        // 已拥有的道具优先不再出现；9 种道具全买过之后允许重复上架（与原版一致，可叠加）
        HashSet<Stats_Goods> ownedItems = BuildOwnedItemSet();
        // 同一批货架上的道具不重复（含锁定槽位保留的商品）
        HashSet<Stats_Goods> batchItems = BuildLockedItemSet();

        // 随机获取商品；被玩家锁定的槽位保留原商品（跨回合刷新同样保留）
        for (int i = 0; i < refreshCount; i++)
        {
            bool wasSold = previousSold != null && i < previousSold.Length && previousSold[i];
            if (IsSlotLocked(i) && currentShopGoods[i] != null && !wasSold) continue;

            currentShopGoods[i] = GetRandomShopGoods(ownedItems, batchItems);

            // 按当前波次决定这格商品的档位：前两波固定 I 级，之后逐波解锁 II/III/IV 级
            currentShopTiers[i] = RollGoodsTier(currentShopGoods[i]);

            // 同一批货架上的道具也不重复
            if (currentShopGoods[i] != null && currentShopGoods[i].goodItemClass == ItemClass.Item)
            {
                batchItems.Add(currentShopGoods[i]);
            }
        }

        // 按概率把其中一格替换成角色商品（不稀释武器池，且默认每次最多 1 张）
        TryAddCharacterGood();

        // 显示到UI
        UpdateShopUI();
    }

    /// <summary>
    /// 玩家已经拥有的道具。刷新时优先避开，但道具全部买过之后会重新允许上架，
    /// 避免后期商店只剩武器（原版道具也可以重复获得并叠加）。
    /// </summary>
    HashSet<Stats_Goods> BuildOwnedItemSet()
    {
        HashSet<Stats_Goods> owned = new HashSet<Stats_Goods>();

        Player player = FindObjectOfType<Player>();
        if (player != null && player.OwnedItems != null)
        {
            foreach (Stats_ItemGoods item in player.OwnedItems)
            {
                if (item != null) owned.Add(item);
            }
        }

        return owned;
    }

    /// <summary>
    /// 锁定槽位保留的道具：本批新刷出的商品不能与它们重复
    /// </summary>
    HashSet<Stats_Goods> BuildLockedItemSet()
    {
        HashSet<Stats_Goods> locked = new HashSet<Stats_Goods>();

        for (int i = 0; i < currentShopGoods.Count; i++)
        {
            if (IsSlotLocked(i) && currentShopGoods[i] != null && currentShopGoods[i].goodItemClass == ItemClass.Item)
            {
                locked.Add(currentShopGoods[i]);
            }
        }

        return locked;
    }

    /// <summary>
    /// 按武器/道具权重从商品池抽取一件商品，权重只影响两类商品的比例，同类内部等概率。
    /// 道具按三级优先：没拥有过的 → 本批没用到的 → 全部道具（都买过时允许重复）。
    /// </summary>
    Stats_Goods GetRandomShopGoods(HashSet<Stats_Goods> ownedItems, HashSet<Stats_Goods> batchItems)
    {
        List<Stats_Goods> weapons = new List<Stats_Goods>();
        List<Stats_Goods> freshOther = new List<Stats_Goods>();//没拥有过、本批也没用到的
        List<Stats_Goods> unusedOther = new List<Stats_Goods>();//本批没用到的（允许已拥有）
        List<Stats_Goods> allOther = new List<Stats_Goods>();//所有非武器商品

        foreach (Stats_Goods goods in allGoodsPool)
        {
            if (goods == null) continue;
            if (goods.goodItemClass == ItemClass.Weapon)
            {
                weapons.Add(goods);
                continue;
            }

            allOther.Add(goods);

            // 同一批货架上的道具不重复
            if (batchItems != null && batchItems.Contains(goods)) continue;
            unusedOther.Add(goods);

            if (goods.goodItemClass != ItemClass.Item || ownedItems == null || !ownedItems.Contains(goods))
            {
                freshOther.Add(goods);
            }
        }

        // 优先没拥有过的道具；都买过了就允许重复上架（否则后期商店会只剩武器）
        List<Stats_Goods> otherCandidates = freshOther.Count > 0 ? freshOther
            : (unusedOther.Count > 0 ? unusedOther : allOther);

        float weaponWeight = weapons.Count > 0 ? Mathf.Max(0f, weaponGoodsWeight) : 0f;
        float itemWeight = otherCandidates.Count > 0 ? Mathf.Max(0f, itemGoodsWeight) : 0f;

        // 池为空或两类权重都为 0 时退回整池等概率，避免货架全空
        if (weaponWeight + itemWeight <= 0f)
        {
            return allGoodsPool.Count > 0 ? allGoodsPool[Random.Range(0, allGoodsPool.Count)] : null;
        }

        if (Random.value * (weaponWeight + itemWeight) < weaponWeight)
        {
            return weapons[Random.Range(0, weapons.Count)];
        }
        return otherCandidates[Random.Range(0, otherCandidates.Count)];
    }

    /// <summary>
    /// 按当前波次掷出这格商品的档位（0=I 级 … 3=IV 级）。
    /// 前两波固定 I 级；之后按 tier2/3/4StartWave 逐个解锁更高档，且高级货永远只占一部分，
    /// 保证低档商品一直在架上（低档是合成高级货的原料）。
    /// 角色商品不参与档位，固定 I 级。
    /// </summary>
    int RollGoodsTier(Stats_Goods goods)
    {
        if (goods == null) return 0;
        if (goods.goodItemClass != ItemClass.Weapon && goods.goodItemClass != ItemClass.Item) return 0;

        float[] weights;
        if (currentWaveNumber >= tier4StartWave) weights = new float[] { 0.50f, 0.30f, 0.15f, 0.05f };
        else if (currentWaveNumber >= tier3StartWave) weights = new float[] { 0.60f, 0.30f, 0.10f, 0f };
        else if (currentWaveNumber >= tier2StartWave) weights = new float[] { 0.75f, 0.25f, 0f, 0f };
        else weights = new float[] { 1f, 0f, 0f, 0f };

        float total = 0f;
        foreach (float weight in weights) total += Mathf.Max(0f, weight);
        if (total <= 0f) return 0;

        float roll = Random.value * total;
        for (int t = 0; t < weights.Length; t++)
        {
            roll -= Mathf.Max(0f, weights[t]);
            if (roll <= 0f) return t;
        }
        return 0;
    }

    /// <summary>
    /// 指定档位商品的售价：武器直接用预制体上配置的档位价格，道具按档位倍数放大基础价。
    /// </summary>
    public int GetGoodsPrice(Stats_Goods goods, int tier)
    {
        if (goods == null) return 0;
        if (tier <= 0) return goods.goodsPrice;

        if (goods.goodItemClass == ItemClass.Weapon && goods.goodsGameObject != null)
        {
            WeaponBase weapon = goods.goodsGameObject.GetComponent<WeaponBase>();
            if (weapon != null)
            {
                int weaponPrice = weapon.GetTierPrice(tier);
                if (weaponPrice > 0) return weaponPrice;
            }
        }
        return Mathf.RoundToInt(goods.goodsPrice * Stats_ItemGoods.TierPriceMultiplier(tier));
    }

    /// <summary>
    /// 指定货架格是否被玩家锁定
    /// </summary>
    bool IsSlotLocked(int index)
    {
        return index >= 0 && index < shopSlots.Length
            && shopSlots[index] != null && shopSlots[index].IsLocked;
    }

    /// <summary>
    /// 按 characterGoodsChance 概率插入一张角色商品：
    /// 优先替换货架上的随机一格，货架未满则直接追加；已拥有的当前角色不会出现。
    /// </summary>
    void TryAddCharacterGood()
    {
        if (characterGoodsPool.Count == 0) return;
        if (Random.value > characterGoodsChance) return;

        // 当前角色不再刷出，避免买到重复角色
        string currentCharacterID = null;
        Player player = FindObjectOfType<Player>();
        if (player != null && player.playerStats != null)
        {
            currentCharacterID = player.playerStats.StatID;
        }

        List<Stats_Goods> candidates = new List<Stats_Goods>();
        foreach (Stats_Goods goods in characterGoodsPool)
        {
            Stats_CharacterGoods characterGoods = goods as Stats_CharacterGoods;
            if (characterGoods == null || string.IsNullOrEmpty(characterGoods.characterStatID)) continue;
            if (!string.IsNullOrEmpty(currentCharacterID) && characterGoods.characterStatID == currentCharacterID) continue;
            candidates.Add(goods);
        }
        if (candidates.Count == 0) return;

        Stats_Goods chosen = candidates[Random.Range(0, candidates.Count)];

        // 只在未锁定的格子里替换，锁定的槽位保持原商品
        List<int> replaceableIndices = new List<int>();
        for (int i = 0; i < refreshCount && i < currentShopGoods.Count; i++)
        {
            if (currentShopGoods[i] == null || IsSlotLocked(i)) continue;
            replaceableIndices.Add(i);
        }

        if (replaceableIndices.Count > 0)
        {
            int target = replaceableIndices[Random.Range(0, replaceableIndices.Count)];
            currentShopGoods[target] = chosen;
            currentShopTiers[target] = 0; // 角色商品不分档
        }
        else if (currentShopGoods.Count < refreshCount)
        {
            currentShopGoods.Add(chosen);
            currentShopTiers.Add(0);
        }
    }

    public void OnClickRefresh()//点击刷新按钮：金钱不足时无法刷新，扣费成功后才刷新（刷新价取本回合波次配置）
    {
        if (MoneyManager.Instance == null) return;
        if (!MoneyManager.Instance.TrySpendMoney(currentRefreshPrice))
        {
            AudioManager.PlaySfx("cant_buy");
            return;
        }
        AudioManager.PlaySfx("buy");
        RefreshShop();

        // 刷新后立即存档：记录这一批新货架（商品/档位/锁定/已售），退出再继续不会重新随机
        if (SaveManager.Instance != null) SaveManager.Instance.SaveGame();
    }

    public void BuyGoods(int index)//购买
    {
        if (isSold[index]) return;

        var goods = currentShopGoods[index];
        if (goods == null) return;

        // 这格商品的实际档位与售价（高级货更贵）
        int tier = index < currentShopTiers.Count ? currentShopTiers[index] : 0;
        int price = GetGoodsPrice(goods, tier);

        // 武器槽已满时：只有能直接合成的武器（同款同档）才允许购买，
        // 其余武器点击后原地无效——不扣钱、商品不消失、武器栏不变
        if (goods.goodItemClass == ItemClass.Weapon && WeaponManager.Instance != null
            && !WeaponManager.Instance.HasEmptyWeaponSlot()
            && !WeaponManager.Instance.CanAutoCombine(goods.goodsGameObject, tier))
        {
            AudioManager.PlaySfx("cant_buy");
            return;
        }

        // 金钱管理器缺失或金钱不足时无法购买（TrySpendMoney 内部会打印警告）
        if (MoneyManager.Instance == null) return;
        if (!MoneyManager.Instance.TrySpendMoney(price))
        {
            AudioManager.PlaySfx("cant_buy");
            return;
        }

        AudioManager.PlaySfx("buy");

        // 执行效果
        ApplyGoods(goods, tier, price);

        // 标记已购买
        isSold[index] = true;

        // 买走锁定的商品后自动解锁，避免该格一直锁定却已售空
        if (index < shopSlots.Length && shopSlots[index] != null && shopSlots[index].IsLocked)
        {
            shopSlots[index].SetLocked(false);
        }

        UpdateShopUI();

        // 购买成功后立即存档：商店阶段退出游戏再继续，刚买的东西不会丢
        SaveManager saveManager = SaveManager.GetOrCreateInstance();
        if (saveManager != null) saveManager.SaveGame();
    }

    void UpdateShopUI()//刷新商店UI
    {
        for (int i = 0; i < shopSlots.Length; i++)
        {
            Stats_Goods goods = i < currentShopGoods.Count ? currentShopGoods[i] : null;
            bool sold = isSold != null && i < isSold.Length && isSold[i];
            bool shouldShow = goods != null && !sold;
            shopSlots[i].gameObject.SetActive(shouldShow);

            if (shouldShow)
            {
                int tier = i < currentShopTiers.Count ? currentShopTiers[i] : 0;
                shopSlots[i].SetGoods(goods, i, sold, tier, GetGoodsPrice(goods, tier));
            }
        }

        // 货架内容变化（刷新/购买）后，重新评估刷新按钮与各槽购买按钮的文本颜色
        RefreshMoneyColors();
    }

    /// <summary>
    /// 把当前货架写进存档：每格记录商品资产名、档位、是否锁定、是否已售。
    /// </summary>
    public void WriteShopSaveData(RunSaveData data)
    {
        if (data == null) return;

        data.shopSlots.Clear();
        for (int i = 0; i < refreshCount; i++)
        {
            Stats_Goods goods = i < currentShopGoods.Count ? currentShopGoods[i] : null;
            if (goods == null) continue;

            data.shopSlots.Add(new ShopSlotSaveEntry
            {
                slotIndex = i,
                goodsName = goods.name,
                tier = i < currentShopTiers.Count ? currentShopTiers[i] : 0,
                locked = IsSlotLocked(i),
                sold = isSold != null && i < isSold.Length && isSold[i]
            });
        }
    }

    /// <summary>
    /// 商店弹出时尝试取一次读档暂存的货架数据；没有则保持当前随机结果。
    /// </summary>
    void TryRestoreShopFromSave()
    {
        if (SaveManager.Instance == null) return;

        RunSaveData data = SaveManager.Instance.TakeShopRestoreData();
        if (data != null) RestoreShopFromSave(data);
    }

    /// <summary>
    /// 按存档重建货架：商品不再随机，锁定/已售状态一并恢复，随后刷新 UI。
    /// </summary>
    public void RestoreShopFromSave(RunSaveData data)
    {
        if (data == null || data.shopSlots == null || data.shopSlots.Count == 0) return;

        Stats_Goods[] allGoods = Resources.LoadAll<Stats_Goods>(goodsResourcesPath);

        // 先清空为 refreshCount 个空格，再按存档逐格填回
        currentShopGoods.Clear();
        currentShopTiers.Clear();
        for (int i = 0; i < refreshCount; i++)
        {
            currentShopGoods.Add(null);
            currentShopTiers.Add(0);
        }
        isSold = new bool[refreshCount];

        bool[] lockedFlags = new bool[refreshCount];
        foreach (ShopSlotSaveEntry entry in data.shopSlots)
        {
            if (entry == null) continue;
            if (entry.slotIndex < 0 || entry.slotIndex >= refreshCount) continue;

            Stats_Goods found = null;
            foreach (Stats_Goods goods in allGoods)
            {
                if (goods != null && goods.name == entry.goodsName) { found = goods; break; }
            }
            if (found == null)
            {
                Debug.LogWarning($"ShopManager：存档里的商品 {entry.goodsName} 已不存在，该格保持空置");
                continue;
            }

            currentShopGoods[entry.slotIndex] = found;
            currentShopTiers[entry.slotIndex] = entry.tier;
            isSold[entry.slotIndex] = entry.sold;
            lockedFlags[entry.slotIndex] = entry.locked;
        }

        UpdateShopUI();

        // 锁定状态的界面图标要在 SetGoods 之后再写，避免被刷新成默认状态
        for (int i = 0; i < refreshCount && i < shopSlots.Length; i++)
        {
            if (shopSlots[i] == null || shopSlots[i].gameObject.activeSelf == false) continue;
            shopSlots[i].SetLocked(lockedFlags[i]);
        }
    }

    void ApplyGoods(Stats_Goods goods, int tier, int price)
    {
        switch (goods.goodItemClass)
        {
            case ItemClass.Weapon:

                // 优先装备到第一个空槽（装备时就带档位，直接是一把高级武器）
                for (int i = 0; i < WeaponManager.Instance.weaponPositions.Length; i++)
                {
                    if (WeaponManager.Instance.GetWeaponInSlot(i) == null)
                    {
                        WeaponManager.Instance.AddWeapon(i, goods.goodsGameObject, goods, tier);
                        return;
                    }
                }
                // 满槽：已持有同款同档武器则自动合成升一档（消耗新买的这把）。
                // 无法合成的武器在 BuyGoods 入口就被拦下（点击无效），这里只是兜底退款
                if (!WeaponManager.Instance.TryAutoCombine(goods.goodsGameObject, tier))
                {
                    MoneyManager.Instance.AddMoney(price);
                }
                break;

            case ItemClass.Item:
            {
                // 道具：把属性加成（按档位放大）写入玩家并记录进背包（道具栏显示）
                Stats_ItemGoods itemGoods = goods as Stats_ItemGoods;
                Player player = FindObjectOfType<Player>();
                if (itemGoods != null && player != null)
                {
                    player.AddItem(itemGoods, tier);
                }
                else
                {
                    // 配置不完整时不生效，原价退款
                    Debug.LogWarning($"ShopManager：道具 {goods.goodsName} 无法生效（缺少 Stats_ItemGoods 或场景中没有 Player），已退款");
                    MoneyManager.Instance.AddMoney(price);
                }
                break;
            }

            case ItemClass.Character:
                ApplyCharacterGoods(goods);
                break;
        }
    }

    /// <summary>
    /// 角色商品：把玩家当前角色替换为商品对应的 Stats_Player。
    /// 换人失败（配置缺失、买到的就是当前角色）时原价退款，避免扣钱不生效。
    /// </summary>
    void ApplyCharacterGoods(Stats_Goods goods)
    {
        Stats_CharacterGoods characterGoods = goods as Stats_CharacterGoods;
        Player player = FindObjectOfType<Player>();
        Stats_Player newCharacter = characterGoods != null ? characterGoods.GetCharacterStats() : null;

        if (characterGoods == null || newCharacter == null || player == null)
        {
            Debug.LogError($"ShopManager：角色商品 {goods.goodsName} 无法生效（未配置角色或场景中找不到 Player），已退款");
            RefundGoods(goods.goodsPrice);
            return;
        }

        // 已经是该角色：不重复换人，直接退款
        if (player.playerStats != null && player.playerStats.StatID == newCharacter.StatID)
        {
            Debug.Log($"ShopManager：当前已经是角色 {newCharacter.StatID}，退款 {goods.goodsPrice}");
            RefundGoods(goods.goodsPrice);
            return;
        }

        player.SwapCharacter(newCharacter);
    }

    // 商品购买失败/无效时原价退回
    void RefundGoods(int price)
    {
        if (MoneyManager.Instance != null)
        {
            MoneyManager.Instance.AddMoney(price);
        }
    }


    void StartNextWave()
    {
        AudioManager.PlaySfx("ui_click");
        EventCenter.GetInstance().EventTrigger("StartNextWave");

    }

    public void OpenShop() => shopPanel.SetActive(true);
    public void CloseShop() => shopPanel.SetActive(false);
}
