using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 武器选择 UI 控制器。
/// 场景配置：将本脚本挂到场景中的 WeaponSelectPanel 上。
/// 武器卡片会自动生成在 weaponContent 中（若未设置 weaponContent，
/// 则直接生成在 WeaponSelectPanel 自身下）。
/// 点击武器卡片后立即纳入武器库（装备到空槽位）并直接开始游戏。
/// </summary>
public class WeaponSelectUI : MonoBehaviour
{
    [Header("武器卡片容器（可选）")]
    [Tooltip("放置武器卡片的父物体。若不设置，则直接在本面板下生成卡片")]
    public RectTransform weaponContent;

    [Header("武器卡片预制体（可选）")]
    [Tooltip("武器卡片按钮预制体。若不设置，将用代码动态生成基础按钮")]
    public GameObject weaponCardPrefab;

    [Header("样式")]
    [Tooltip("卡片宽度")]
    public float cardWidth = 350f;
    [Tooltip("卡片高度")]
    public float cardHeight = 350f;
    [Tooltip("卡片间距")]
    public float cardSpacing = 20f;

    [Header("未解锁格子")]
    [Tooltip("在已解锁武器卡片后面追加的未解锁格子数量（不可点击，显示锁定图标）")]
    public int lockedSlotCount = 3;
    [Tooltip("未解锁格子显示的锁定图标路径（相对于 Resources 文件夹，不含扩展名）")]
    public string lockedIconPath = "ArtRes/UI/Shop/locked_icon";

    // 未解锁格子的命名前缀（同时用于刷新时的清理）
    const string LockedCardPrefix = "WeaponCard_Locked_";

    private List<Stats_Goods> weaponList;

    private void Start()
    {
        Initialize();
    }

    /// <summary>
    /// 初始化武器选择 UI（加载武器列表并生成卡片）。
    /// 可由外部在运行时动态添加组件后调用。
    /// </summary>
    public void Initialize()
    {
        InitWeaponList();
        RefreshUI();
    }

    /// <summary>
    /// 从 WeaponSelectManager 加载所有可选武器
    /// </summary>
    void InitWeaponList()
    {
        var manager = WeaponSelectManager.GetOrCreateInstance();
        weaponList = manager.GetAvailableWeapons();
        if (weaponList == null || weaponList.Count == 0)
        {
            Debug.LogError("WeaponSelectUI: 未找到任何可选武器数据");
        }
    }

    /// <summary>
    /// 生成武器卡片
    /// </summary>
    void RefreshUI()
    {
        // 如果未设置 weaponContent，则使用面板自身作为卡片容器
        if (weaponContent == null)
        {
            weaponContent = transform as RectTransform;
            if (weaponContent == null)
            {
                Debug.LogError("WeaponSelectUI: 无法获取 RectTransform");
                return;
            }
        }

        // 清空旧卡片（仅清理由本脚本动态生成的武器卡片）
        List<GameObject> toDestroy = new List<GameObject>();
        foreach (Transform child in weaponContent)
        {
            if (child.name.StartsWith("WeaponCard_"))
            {
                toDestroy.Add(child.gameObject);
            }
        }
        foreach (GameObject go in toDestroy)
        {
            Destroy(go);
        }

        if (weaponList == null) return;

        // 总格子数 = 已解锁武器 + 未解锁格子，横向居中布局（锁定格尺寸/间距与普通格一致）
        int totalCount = weaponList.Count + Mathf.Max(0, lockedSlotCount);
        float totalWidth = totalCount * cardWidth + (totalCount - 1) * cardSpacing;
        float startX = -totalWidth / 2f + cardWidth / 2f;

        for (int i = 0; i < totalCount; i++)
        {
            GameObject card;
            if (i < weaponList.Count)
            {
                // 已解锁武器卡片
                card = CreateWeaponCard(weaponList[i]);
            }
            else
            {
                // 未解锁格子
                card = CreateLockedCard(LockedCardPrefix + (i - weaponList.Count));
            }
            card.transform.SetParent(weaponContent, false);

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
            Debug.LogWarning($"WeaponSelectUI: 未找到锁定图标 {lockedIconPath}");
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
    /// 创建单个武器卡片（灰色背景 + 武器图标）
    /// </summary>
    GameObject CreateWeaponCard(Stats_Goods goods)
    {
        GameObject card;
        if (weaponCardPrefab != null)
        {
            card = Instantiate(weaponCardPrefab);
        }
        else
        {
            // 动态生成按钮
            card = new GameObject("WeaponCard_" + goods.goodsName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));

            // 底层：灰色背景
            Image bg = card.GetComponent<Image>();
            bg.color = new Color(0.5f, 0.5f, 0.5f, 1f);

            // 中层：武器图标（使用商品配置的图标）
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(card.transform, false);
            Image iconImg = iconObj.GetComponent<Image>();
            if (goods.goodsIconImage != null)
            {
                iconImg.sprite = goods.goodsIconImage;
                iconImg.preserveAspect = true;
            }
            else
            {
                Debug.LogWarning($"WeaponSelectUI: 武器 {goods.goodsName} 未配置图标（goodsIconImage）");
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
            btn.onClick.AddListener(() => OnWeaponCardClick(goods));
        }

        return card;
    }

    /// <summary>
    /// 点击武器卡片：立即纳入武器库并直接开始游戏
    /// </summary>
    void OnWeaponCardClick(Stats_Goods goods)
    {
        var manager = WeaponSelectManager.GetOrCreateInstance();

        // 选中该武器
        bool success = manager.ToggleSelect(goods);
        if (!success) return; // 超出上限等情况下不继续
        Debug.Log($"WeaponSelectUI: 选择武器 {goods.goodsName}");

        // 装备选中的武器
        manager.ApplySelectedWeapons();
        // 清空选择记录（武器已装备，避免重复装备）
        manager.ClearSelection();
        // 隐藏武器选择面板
        gameObject.SetActive(false);

        // 通知 MyUIManager 武器选择完成，由它判定游戏正式开始（角色+武器都已选择）
        if (MyUIManager.Instance != null)
        {
            MyUIManager.Instance.NotifyWeaponSelected();
        }
        else
        {
            Debug.LogError("WeaponSelectUI: 场景中未找到 MyUIManager，无法进行游戏开始判定");
            EventCenter.GetInstance().EventTrigger("OnStartGame");
        }
    }
}
