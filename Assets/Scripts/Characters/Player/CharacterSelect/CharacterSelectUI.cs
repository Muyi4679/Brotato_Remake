using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 角色选择 UI 控制器。
/// 场景配置：将本脚本挂到场景中的 CharChoosePanel 上。
/// 角色按钮会自动生成在 characterContent 中（若未设置 characterContent，
/// 则直接生成在 CharChoosePanel 自身下）。
/// 脚本会自动从 CharacterDataManager 加载所有玩家角色并生成按钮。
/// </summary>
public class CharacterSelectUI : MonoBehaviour
{
    [Header("角色按钮容器（可选）")]
    [Tooltip("放置角色按钮的父物体。若不设置，则直接在本面板下生成按钮")]
    public RectTransform characterContent;

    [Header("确认按钮（可选）")]
    [Tooltip("确认选择的按钮。若不设置，则点击角色卡片即确认并开始游戏")]
    public Button confirmButton;

    [Header("角色卡片预制体（可选）")]
    [Tooltip("角色卡片按钮预制体。若不设置，将用代码动态生成基础按钮")]
    public GameObject characterCardPrefab;

    [Header("样式")]
    [Tooltip("按钮宽度")]
    public float cardWidth = 350f;
    [Tooltip("按钮高度")]
    public float cardHeight = 350f;
    [Tooltip("按钮间距")]
    public float cardSpacing = 20f;

    [Header("未解锁格子")]
    [Tooltip("在已解锁角色卡片后面追加的未解锁格子数量（不可点击，显示锁定图标）")]
    public int lockedSlotCount = 3;
    [Tooltip("未解锁格子显示的锁定图标路径（相对于 Resources 文件夹，不含扩展名）")]
    public string lockedIconPath = "ArtRes/UI/Shop/locked_icon";

    // 未解锁格子的命名前缀（同时用于刷新时的清理和高亮时跳过）
    const string LockedCardPrefix = "Card_Locked_";

    private List<Stats_Player> characterList;
    private Stats_Player currentSelected;
    private GameObject currentSelectedCard;

    private void Start()
    {
        Initialize();
    }

    /// <summary>
    /// 初始化角色选择 UI（加载角色列表并生成按钮）。
    /// 可由外部在运行时动态添加组件后调用。
    /// </summary>
    public void Initialize()
    {
        InitCharacterList();
        RefreshUI();

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(OnConfirmClick);
            confirmButton.onClick.AddListener(OnConfirmClick);
        }
    }

    private void OnDestroy()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(OnConfirmClick);
        }
    }

    /// <summary>
    /// 从 CharacterDataManager 加载所有玩家角色
    /// </summary>
    void InitCharacterList()
    {
        // 确保 CharacterSelectManager 存在（不存在则自动创建）
        var manager = CharacterSelectManager.GetOrCreateInstance();
        characterList = manager.GetAllPlayerCharacters();
        if (characterList == null || characterList.Count == 0)
        {
            Debug.LogError("CharacterSelectUI: 未找到任何玩家角色数据");
        }
    }

    /// <summary>
    /// 生成角色按钮
    /// </summary>
    void RefreshUI()
    {
        // 如果未设置 characterContent，则使用面板自身作为按钮容器
        if (characterContent == null)
        {
            characterContent = transform as RectTransform;
            if (characterContent == null)
            {
                Debug.LogError("CharacterSelectUI: 无法获取 RectTransform");
                return;
            }
        }

        // 清空旧按钮（仅清理由本脚本动态生成的角色卡片）
        List<GameObject> toDestroy = new List<GameObject>();
        foreach (Transform child in characterContent)
        {
            if (child.name.StartsWith("Card_"))
            {
                toDestroy.Add(child.gameObject);
            }
        }
        foreach (GameObject go in toDestroy)
        {
            Destroy(go);
        }

        if (characterList == null) return;

        // 总格子数 = 已解锁角色 + 未解锁格子，横向居中布局（锁定格尺寸/间距与普通格一致）
        int totalCount = characterList.Count + Mathf.Max(0, lockedSlotCount);
        float totalWidth = totalCount * cardWidth + (totalCount - 1) * cardSpacing;
        float startX = -totalWidth / 2f + cardWidth / 2f;

        for (int i = 0; i < totalCount; i++)
        {
            GameObject card;
            if (i < characterList.Count)
            {
                // 已解锁角色卡片
                card = CreateCharacterCard(characterList[i]);
            }
            else
            {
                // 未解锁格子
                card = CreateLockedCard(LockedCardPrefix + (i - characterList.Count));
            }
            card.transform.SetParent(characterContent, false);

            // 设置位置
            RectTransform rt = card.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(cardWidth, cardHeight);
                rt.anchoredPosition = new Vector2(startX + i * (cardWidth + cardSpacing), 0);
            }
        }
    }

    /// <summary>
    /// 创建未解锁格子：与普通卡片同尺寸、同灰色底，仅显示锁定图标且不带 Button（不可点击、不会有禁用染色）
    /// </summary>
    GameObject CreateLockedCard(string cardName)
    {
        GameObject card = new GameObject(cardName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));

        // 底层：与普通卡片相同的灰色背景
        Image bg = card.GetComponent<Image>();
        bg.color = new Color(0.5f, 0.5f, 0.5f, 1f);
        bg.raycastTarget = false;//不拦截点击

        // 中层：锁定图标（尺寸与普通卡片 Icon 一致）
        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconObj.transform.SetParent(card.transform, false);
        Image iconImg = iconObj.GetComponent<Image>();
        Sprite lockedSprite = Resources.Load<Sprite>(lockedIconPath);
        if (lockedSprite != null)
        {
            iconImg.sprite = lockedSprite;
            iconImg.preserveAspect = true;
        }
        else
        {
            Debug.LogWarning($"CharacterSelectUI: 未找到锁定图标 {lockedIconPath}");
        }
        iconImg.raycastTarget = false;
        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.sizeDelta = new Vector2(cardWidth * 0.7f, cardWidth * 0.7f);
        iconRt.anchoredPosition = Vector2.zero;

        return card;
    }

    /// <summary>
    /// 创建单个角色卡片（深蓝色背景 + 角色 Icon + 名字）
    /// </summary>
    GameObject CreateCharacterCard(Stats_Player charData)
    {
        GameObject card;
        if (characterCardPrefab != null)
        {
            card = Instantiate(characterCardPrefab);
        }
        else
        {
            // 动态生成按钮
            card = new GameObject("Card_" + charData.StatID, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));

            // 底层：灰色背景
            Image bg = card.GetComponent<Image>();
            bg.color = new Color(0.5f, 0.5f, 0.5f, 1f);

            // 中层：角色 Icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(card.transform, false);
            Image iconImg = iconObj.GetComponent<Image>();
            // 尝试加载角色 Icon：优先使用 SO 中配置的 iconPath，否则按“{角色ID小写}_icon”约定拼接
            string iconPath = !string.IsNullOrEmpty(charData.iconPath)
                ? charData.iconPath
                : $"ArtRes/Characters/Player/Characters/{charData.StatID.ToLower()}/{charData.StatID.ToLower()}_icon";
            Sprite iconSprite = Resources.Load<Sprite>(iconPath);
            if (iconSprite != null)
            {
                iconImg.sprite = iconSprite;
                iconImg.preserveAspect = true;
            }
            else
            {
                // 加载失败则不显示 Icon
                Debug.LogWarning($"CharacterSelectUI: 未找到角色图标 {iconPath}");
            }
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(cardWidth * 0.7f, cardWidth * 0.7f);
            iconRt.anchoredPosition = Vector2.zero;
        }

        Button btn = card.GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick.AddListener(() => OnCharacterCardClick(charData, card));
        }

        return card;
    }

    /// <summary>
    /// 点击角色卡片
    /// </summary>
    void OnCharacterCardClick(Stats_Player charData, GameObject card)
    {
        currentSelected = charData;
        currentSelectedCard = card;

        // 高亮选中（仅修改角色卡片背景，不影响 Icon 等子物体；未解锁格子跳过）
        foreach (Transform child in characterContent)
        {
            if (!child.name.StartsWith("Card_") || child.name.StartsWith(LockedCardPrefix)) continue;
            Image img = child.GetComponent<Image>();
            if (img != null)
            {
                // 选中：深灰色；未选中：灰色背景
                img.color = (child.gameObject == card)
                    ? new Color(0.3f, 0.3f, 0.3f, 1f)
                    : new Color(0.5f, 0.5f, 0.5f, 1f);
            }
        }

        CharacterSelectManager.GetOrCreateInstance().SetSelectedCharacter(charData.StatID);
        Debug.Log($"CharacterSelectUI: 选中角色 {charData.StatID}");

        // 如果没有确认按钮，则点击卡片即确认开始游戏
        if (confirmButton == null)
        {
            StartGame();
        }
    }

    /// <summary>
    /// 点击确认按钮
    /// </summary>
    void OnConfirmClick()
    {
        if (currentSelected == null)
        {
            Debug.LogWarning("CharacterSelectUI: 请先选择一个角色");
            return;
        }
        StartGame();
    }

    /// <summary>
    /// 确认角色选择并进入下一步。
    /// 游戏开始由 MyUIManager 统一判定：选完角色和武器后才会正式开始。
    /// </summary>
    void StartGame()
    {
        if (currentSelected != null)
        {
            CharacterSelectManager.GetOrCreateInstance().SetSelectedCharacter(currentSelected.StatID);
        }
        // 隐藏角色选择面板
        gameObject.SetActive(false);

        // 通知 MyUIManager 角色选择完成，由它决定进入武器选择或判定开始游戏
        if (MyUIManager.Instance != null)
        {
            MyUIManager.Instance.NotifyCharacterSelected();
        }
        else
        {
            Debug.LogError("CharacterSelectUI: 场景中未找到 MyUIManager，无法进行游戏开始判定");
            EventCenter.GetInstance().EventTrigger("OnStartGame");
        }
    }
}
