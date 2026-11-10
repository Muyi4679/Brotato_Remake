using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 角色选择 UI：上方详情面板展示当前所选土豆的全身图、名字与属性，下方是角色图标网格。
/// 鼠标悬停在图标上即切换选中并预览属性，点击图标即确认选择并进入武器选择。
/// 不包含记录、运行选项等原版附加内容，背景沿用 CharChoosePanel 现有的半透明黑底。
/// </summary>
public class CharacterSelectUI : MonoBehaviour
{
    [Header("角色网格")]
    [Tooltip("单个角色图标按钮的边长")]
    public float gridCardSize = 280f;
    [Tooltip("图标按钮之间的间距")]
    public float gridSpacing = 28f;
    [Tooltip("网格最多几列")]
    public int gridColumns = 9;
    [Tooltip("在角色图标后面追加的未解锁格子数量")]
    public int lockedSlotCount = 0;
    [Tooltip("未解锁格子显示的锁定图标路径（相对于 Resources 文件夹，不含扩展名）")]
    public string lockedIconPath = "ArtRes/UI/Shop/locked_icon";

    [Header("详情面板")]
    [Tooltip("详情面板尺寸")]
    public Vector2 detailPanelSize = new Vector2(1500f, 900f);
    [Tooltip("详情面板距屏幕顶部的距离")]
    public float detailPanelTopOffset = 520f;
    [Tooltip("左侧全身预览卡尺寸")]
    public float previewCardSize = 520f;

    private List<Stats_Player> characterList;
    private Stats_Player currentSelected;

    private GameObject gridRoot;
    private Image previewImage;
    private Text nameText;
    private Text statsText;
    private Font uiFont;
    private bool uiBuilt;

    // 按角色 StatID 记录网格卡片的背景和描边，用于切换选中态
    private readonly Dictionary<string, Image> cardBackgrounds = new Dictionary<string, Image>();
    private readonly Dictionary<string, Outline> cardOutlines = new Dictionary<string, Outline>();

    private static readonly Color CardNormalColor = new Color(0.33f, 0.33f, 0.33f, 1f);
    private static readonly Color CardSelectedColor = new Color(0.58f, 0.58f, 0.58f, 1f);

    private void Start()
    {
        // MyUIManager 可能在 AddComponent 后立刻调用 Initialize，这里避免重复构建
        if (!uiBuilt) Initialize();
    }

    /// <summary>
    /// 初始化/刷新角色选择界面（面板每次打开都会调用）
    /// </summary>
    public void Initialize()
    {
        EnsureUI();
        InitCharacterList();
        RebuildGrid();
        SelectDefaultCharacter();
    }

    /// <summary>
    /// 加载所有可选的玩家角色
    /// </summary>
    void InitCharacterList()
    {
        var manager = CharacterSelectManager.GetOrCreateInstance();
        characterList = manager.GetAllPlayerCharacters();
        if (characterList == null || characterList.Count == 0)
        {
            Debug.LogError("CharacterSelectUI: 未找到任何玩家角色数据");
        }
    }

    /// <summary>
    /// 首次打开时搭建详情面板（网格每次刷新时重建）
    /// </summary>
    void EnsureUI()
    {
        if (uiBuilt) return;

        Text titleText = transform.Find("TitleText") != null
            ? transform.Find("TitleText").GetComponent<Text>()
            : null;
        uiFont = titleText != null ? titleText.font : null;
        if (uiFont == null) uiFont = Resources.Load<Font>("Fonts/NotoSansSC");
        if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        BuildDetailPanel();

        uiBuilt = true;
    }

    /// <summary>
    /// 详情面板：左侧全身图，右侧名字与属性
    /// </summary>
    void BuildDetailPanel()
    {
        GameObject panel = CreateUIObject("CharSelect_DetailPanel", transform,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 1f);
        panelRt.anchorMax = new Vector2(0.5f, 1f);
        panelRt.pivot = new Vector2(0.5f, 1f);
        panelRt.sizeDelta = detailPanelSize;
        panelRt.anchoredPosition = new Vector2(0f, -detailPanelTopOffset);

        Image panelBg = panel.GetComponent<Image>();
        panelBg.color = new Color(0.17f, 0.17f, 0.17f, 0.98f);
        panelBg.raycastTarget = false;

        // 角色名字（面板顶部居中，与原版选人界面一致）
        GameObject nameObj = CreateUIObject("Name", panel.transform,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        RectTransform nameRt = nameObj.GetComponent<RectTransform>();
        nameRt.anchorMin = new Vector2(0.5f, 1f);
        nameRt.anchorMax = new Vector2(0.5f, 1f);
        nameRt.pivot = new Vector2(0.5f, 1f);
        nameRt.anchoredPosition = new Vector2(0f, -24f);
        nameRt.sizeDelta = new Vector2(1400f, 96f);
        nameText = SetupText(nameObj, 64, TextAnchor.MiddleCenter);

        // 左侧全身预览卡
        GameObject previewCard = CreateUIObject("PreviewCard", panel.transform,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform previewCardRt = previewCard.GetComponent<RectTransform>();
        previewCardRt.anchorMin = new Vector2(0f, 1f);
        previewCardRt.anchorMax = new Vector2(0f, 1f);
        previewCardRt.pivot = new Vector2(0f, 1f);
        previewCardRt.anchoredPosition = new Vector2(70f, -160f);
        previewCardRt.sizeDelta = new Vector2(previewCardSize, previewCardSize);

        Image previewCardBg = previewCard.GetComponent<Image>();
        previewCardBg.color = new Color(0.26f, 0.26f, 0.26f, 1f);
        previewCardBg.raycastTarget = false;

        Outline previewOutline = previewCard.AddComponent<Outline>();
        previewOutline.effectColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        previewOutline.effectDistance = new Vector2(4f, -4f);
        previewOutline.useGraphicAlpha = false;

        GameObject previewObj = CreateUIObject("Preview", previewCard.transform,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform previewRt = previewObj.GetComponent<RectTransform>();
        previewRt.anchorMin = Vector2.zero;
        previewRt.anchorMax = Vector2.one;
        previewRt.offsetMin = new Vector2(10f, 10f);
        previewRt.offsetMax = new Vector2(-10f, -10f);
        previewImage = previewObj.GetComponent<Image>();
        previewImage.preserveAspect = true;
        previewImage.raycastTarget = false;

        // 右侧属性列表
        GameObject statsObj = CreateUIObject("Stats", panel.transform,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        RectTransform statsRt = statsObj.GetComponent<RectTransform>();
        statsRt.anchorMin = new Vector2(0f, 1f);
        statsRt.anchorMax = new Vector2(0f, 1f);
        statsRt.pivot = new Vector2(0f, 1f);
        statsRt.anchoredPosition = new Vector2(620f, -160f);
        statsRt.sizeDelta = new Vector2(820f, 620f);
        statsText = SetupText(statsObj, 44, TextAnchor.UpperLeft);
        statsText.lineSpacing = 1.5f;
        statsText.horizontalOverflow = HorizontalWrapMode.Overflow;
        statsText.verticalOverflow = VerticalWrapMode.Overflow;
    }

    /// <summary>
    /// 重建下方角色图标网格
    /// </summary>
    void RebuildGrid()
    {
        if (gridRoot != null)
        {
            // 先隐藏再销毁，避免本帧和新网格重叠
            gridRoot.SetActive(false);
            Destroy(gridRoot);
            gridRoot = null;
        }
        cardBackgrounds.Clear();
        cardOutlines.Clear();

        if (characterList == null || characterList.Count == 0) return;

        int totalCount = characterList.Count + Mathf.Max(0, lockedSlotCount);
        int maxColumns = Mathf.Max(1, gridColumns);
        int columns = Mathf.Min(totalCount, maxColumns);
        int rows = Mathf.CeilToInt(totalCount / (float)columns);

        float width = columns * gridCardSize + (columns - 1) * gridSpacing;
        float height = rows * gridCardSize + (rows - 1) * gridSpacing;

        gridRoot = CreateUIObject("CharSelect_Grid", transform, typeof(RectTransform));
        RectTransform gridRt = gridRoot.GetComponent<RectTransform>();
        gridRt.anchorMin = new Vector2(0.5f, 0f);
        gridRt.anchorMax = new Vector2(0.5f, 0f);
        gridRt.pivot = new Vector2(0.5f, 0f);
        gridRt.anchoredPosition = new Vector2(0f, 120f);
        gridRt.sizeDelta = new Vector2(width, height);

        for (int i = 0; i < totalCount; i++)
        {
            int row = i / columns;
            int col = i % columns;

            GameObject card = i < characterList.Count
                ? CreateCharacterCard(characterList[i])
                : CreateLockedCard("Card_Locked_" + (i - characterList.Count));

            card.transform.SetParent(gridRoot.transform, false);

            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(gridCardSize, gridCardSize);

            float x = -width / 2f + gridCardSize / 2f + col * (gridCardSize + gridSpacing);
            float y = height / 2f - gridCardSize / 2f - row * (gridCardSize + gridSpacing);
            cardRt.anchoredPosition = new Vector2(x, y);
        }
    }

    /// <summary>
    /// 创建单个角色图标按钮
    /// </summary>
    GameObject CreateCharacterCard(Stats_Player charData)
    {
        GameObject card = CreateUIObject("Card_" + charData.StatID, null,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));

        Image bg = card.GetComponent<Image>();
        bg.color = CardNormalColor;

        Button btn = card.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;//颜色由选中逻辑手动控制
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => OnCharacterCardClick(charData));

        // 鼠标进入格子即选中并预览该角色
        EventTrigger hoverTrigger = card.AddComponent<EventTrigger>();
        EventTrigger.Entry hoverEntry = new EventTrigger.Entry();
        hoverEntry.eventID = EventTriggerType.PointerEnter;
        hoverEntry.callback.AddListener(_ => OnCharacterCardHover(charData));
        hoverTrigger.triggers.Add(hoverEntry);

        Outline outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = false;
        outline.enabled = false;

        GameObject iconObj = CreateUIObject("Icon", card.transform,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        Image iconImg = iconObj.GetComponent<Image>();
        Sprite iconSprite = LoadCharacterIcon(charData);
        if (iconSprite != null)
        {
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
        }
        iconImg.raycastTarget = false;

        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.sizeDelta = new Vector2(gridCardSize * 0.82f, gridCardSize * 0.82f);
        iconRt.anchoredPosition = Vector2.zero;

        if (!cardBackgrounds.ContainsKey(charData.StatID))
        {
            cardBackgrounds.Add(charData.StatID, bg);
            cardOutlines.Add(charData.StatID, outline);
        }

        return card;
    }

    /// <summary>
    /// 创建未解锁格子：灰色底 + 锁定图标，不可点击
    /// </summary>
    GameObject CreateLockedCard(string cardName)
    {
        GameObject card = CreateUIObject(cardName, null,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        Image bg = card.GetComponent<Image>();
        bg.color = new Color(0.45f, 0.45f, 0.45f, 1f);
        bg.raycastTarget = false;

        GameObject iconObj = CreateUIObject("Icon", card.transform,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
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
        iconRt.sizeDelta = new Vector2(gridCardSize * 0.7f, gridCardSize * 0.7f);
        iconRt.anchoredPosition = Vector2.zero;

        return card;
    }

    /// <summary>
    /// 鼠标悬停角色图标：只切换选中角色并刷新详情面板
    /// </summary>
    void OnCharacterCardHover(Stats_Player charData)
    {
        SelectCharacter(charData);
    }

    /// <summary>
    /// 点击角色图标：确认选择该角色并进入武器选择
    /// </summary>
    void OnCharacterCardClick(Stats_Player charData)
    {
        SelectCharacter(charData);
        StartGame();
    }

    /// <summary>
    /// 切换当前选中角色并刷新高亮与详情
    /// </summary>
    void SelectCharacter(Stats_Player charData)
    {
        if (charData == null || charData == currentSelected) return;
        currentSelected = charData;

        foreach (var pair in cardBackgrounds) pair.Value.color = CardNormalColor;
        foreach (var pair in cardOutlines) pair.Value.enabled = false;

        if (cardBackgrounds.TryGetValue(charData.StatID, out Image bg))
        {
            bg.color = CardSelectedColor;
        }
        if (cardOutlines.TryGetValue(charData.StatID, out Outline outline))
        {
            outline.enabled = true;
        }

        UpdateDetail(charData);
    }

    /// <summary>
    /// 默认选中 CharacterSelectManager 当前记录的角色；找不到则选第一个
    /// </summary>
    void SelectDefaultCharacter()
    {
        if (characterList == null || characterList.Count == 0) return;

        string selectedID = CharacterSelectManager.GetOrCreateInstance().GetSelectedCharacterID();
        Stats_Player found = characterList.Find(data => data.StatID == selectedID);
        if (found == null) found = characterList[0];

        SelectCharacter(found);
    }

    /// <summary>
    /// 刷新详情面板：名字、全身图和属性
    /// </summary>
    void UpdateDetail(Stats_Player charData)
    {
        nameText.text = string.IsNullOrEmpty(charData.displayName) ? charData.StatID : charData.displayName;
        statsText.text = BuildStatsText(charData);

        string previewPath = !string.IsNullOrEmpty(charData.appearancePath)
            ? charData.appearancePath
            : charData.iconPath;
        Sprite sprite = !string.IsNullOrEmpty(previewPath)
            ? Resources.Load<Sprite>(previewPath)
            : null;
        if (sprite == null && !string.IsNullOrEmpty(charData.iconPath))
        {
            sprite = Resources.Load<Sprite>(charData.iconPath);
        }

        previewImage.sprite = sprite;
        previewImage.enabled = sprite != null;
    }

    /// <summary>
    /// 属性列表：只列出有数值的属性（与原版选人界面一致），
    /// 正数绿色向上箭头，负数红色向下箭头
    /// </summary>
    string BuildStatsText(Stats_Player charData)
    {
        List<string> lines = new List<string>();
        if (!Mathf.Approximately(charData.maxHealth, 0f))
            lines.Add(StatLine("最大生命值", charData.maxHealth, "", false));
        if (!Mathf.Approximately(charData.moveSpeed, 0f))
            lines.Add(StatLine("移动速度", charData.moveSpeed, "", false));
        if (!Mathf.Approximately(charData.attackSpeed, 0f))
            lines.Add(StatLine("攻击速度", charData.attackSpeed * 100f, "%", true));
        if (!Mathf.Approximately(charData.range, 0f))
            lines.Add(StatLine("攻击范围", charData.range, "", false));
        if (!Mathf.Approximately(charData.hpRegeneration, 0f))
            lines.Add(StatLine("生命再生", charData.hpRegeneration, "/秒", true));
        if (!Mathf.Approximately(charData.percentDamage, 0f))
            lines.Add(StatLine("伤害加成", charData.percentDamage * 100f, "%", true));

        if (lines.Count == 0)
        {
            return "<color=#D6D6D6>该角色没有属性加成</color>";
        }
        return string.Join("\n", lines);
    }

    string StatLine(string label, float value, string suffix, bool showSign)
    {
        bool isZero = Mathf.Approximately(value, 0f);
        bool isNegative = value < 0f;

        string color = isZero ? "#D6D6D6" : (isNegative ? "#FF6B6B" : "#6BFF9E");
        string arrow = isZero ? "·" : (isNegative ? "▼" : "▲");
        string number = isZero
            ? "0"
            : (showSign ? value.ToString("+0.#;-0.#") : value.ToString("0.#"));

        return $"<color={color}>{arrow} {label}  {number}{suffix}</color>";
    }

    Sprite LoadCharacterIcon(Stats_Player charData)
    {
        string path = !string.IsNullOrEmpty(charData.iconPath)
            ? charData.iconPath
            : $"ArtRes/Characters/Player/Characters/{charData.StatID.ToLower()}/{charData.StatID.ToLower()}_icon";

        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
        {
            Debug.LogWarning($"CharacterSelectUI: 未找到角色图标 {path}");
        }
        return sprite;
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

    /// <summary>
    /// 创建 UI 物体的小工具
    /// </summary>
    GameObject CreateUIObject(string objName, Transform parent, params System.Type[] components)
    {
        GameObject go = new GameObject(objName, components);
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    /// <summary>
    /// 统一设置 Text 的字体、字号、对齐和富文本
    /// </summary>
    Text SetupText(GameObject obj, int fontSize, TextAnchor alignment)
    {
        Text text = obj.GetComponent<Text>();
        text.font = uiFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.supportRichText = true;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}
