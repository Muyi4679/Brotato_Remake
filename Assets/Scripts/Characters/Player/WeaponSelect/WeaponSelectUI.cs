﻿using System.Collections;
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

    [Header("网格布局")]
    [Tooltip("每行卡片数量，超出的卡片自动换到下一行依次向下排开")]
    [Min(1)] public int cardsPerRow = 5;

    // 本次布局实际使用的卡片尺寸与间距：武器数量多时按容器宽度等比缩小，避免卡片超出面板
    private float layoutCardWidth;
    private float layoutCardHeight;
    private float layoutCardSpacing;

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

        // 总格子数 = 已解锁武器 + 未解锁格子（锁定格尺寸/间距与普通格一致）
        int totalCount = weaponList.Count + Mathf.Max(0, lockedSlotCount);

        // 网格布局：每行 cardsPerRow 张，放不下的卡片换到下一行依次向下排开
        int perRow = Mathf.Max(1, cardsPerRow);
        int rowCount = Mathf.CeilToInt(totalCount / (float)perRow);

        // 先按配置尺寸计算，若单行超出容器宽度则整体等比缩小（武器越加越多时不至于跑出屏幕）
        layoutCardWidth = cardWidth;
        layoutCardHeight = cardHeight;
        layoutCardSpacing = cardSpacing;

        int maxRowCards = Mathf.Min(perRow, totalCount);
        float maxRowWidth = maxRowCards * layoutCardWidth + (maxRowCards - 1) * layoutCardSpacing;
        float usableWidth = weaponContent.rect.width;
        if (usableWidth > 0f && maxRowWidth > usableWidth)
        {
            float scale = usableWidth / maxRowWidth;
            layoutCardWidth *= scale;
            layoutCardHeight *= scale;
            layoutCardSpacing *= scale;
        }

        // 垂直方向：整块网格在容器中居中，第一行在最上方，后续行依次向下
        float totalHeight = rowCount * layoutCardHeight + (rowCount - 1) * layoutCardSpacing;
        float startY = totalHeight / 2f - layoutCardHeight / 2f;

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
                // 行号与列号：每行 perRow 张，最后一行不满时行内水平居中
                int row = i / perRow;
                int col = i % perRow;
                int cardsInRow = Mathf.Min(perRow, totalCount - row * perRow);
                float rowWidth = cardsInRow * layoutCardWidth + (cardsInRow - 1) * layoutCardSpacing;
                float startX = -rowWidth / 2f + layoutCardWidth / 2f;

                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(layoutCardWidth, layoutCardHeight);
                rt.anchoredPosition = new Vector2(
                    startX + col * (layoutCardWidth + layoutCardSpacing),
                    startY - row * (layoutCardHeight + layoutCardSpacing));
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
        // 图标框与开局武器卡片、商品栏槽位统一：格子较短边 × GoodsIconLayout.CellFill
        GoodsIconLayout.FitToCell(iconImg, new Vector2(layoutCardWidth, layoutCardHeight));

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
            // 图标尺寸统一走 GoodsIconLayout，与未解锁格子、商品栏槽位保持一致
            GoodsIconLayout.FitToCell(iconImg, new Vector2(layoutCardWidth, layoutCardHeight));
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
