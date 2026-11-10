using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 武器栏 UI：同步显示 WeaponManager 6 个武器槽位中已装备武器的图标。
/// 场景配置：挂在商店面板的 WeaponSlots 物体上（其下 Grid 子物体里有 6 个槽位 Image）。
/// 监听 OnWeaponChanged 事件，在武器装备/移除时自动刷新图标；
/// 面板激活（进入商店）时也会自动刷新一次。
/// 每个槽位的图标用一个子 Image 显示：优先复用槽位下已有的子 Image（兼容手动摆放的占位图），没有则自动创建。
/// </summary>
public class WeaponSlotsUI : MonoBehaviour
{
    [Tooltip("槽位容器（6 个槽位 Image 的父物体）。留空则自动找名为 Grid 的子物体，再不行用自身")]
    public Transform slotsParent;

    [Tooltip("隐藏空槽位（暂停面板用）：只显示已有武器的格子，空槽整体不显示；商店里保持关闭")]
    public bool hideEmptySlots;

    private readonly List<Transform> slotRoots = new List<Transform>();//每个槽位物体本身（隐藏空槽用）
    private readonly List<Image> slotIcons = new List<Image>();//每个槽位的图标 Image（槽位物体的子物体）
    private readonly List<Image> slotFrames = new List<Image>();//每个槽位的底色边框 Image（槽位物体自身的 Image）
    private readonly Dictionary<Image, Color> frameBaseColors = new Dictionary<Image, Color>();//槽位边框的原始颜色（未按档位染色时恢复用，只记录一次）
    private readonly Dictionary<Image, Vector2> iconCellSizes = new Dictionary<Image, Vector2>();//每个图标对应的格子尺寸（首次取到有效值后缓存，避免反复按图标自身尺寸收缩）
    private readonly List<WeaponSlotPopup> slotPopups = new List<WeaponSlotPopup>();//每个槽位的详情弹窗（槽位物体的 WeaponPopup 子物体）
    private readonly HashSet<Button> wiredSlotButtons = new HashSet<Button>();//已接过点击事件的槽位按钮（EnsureSlots 会重复调用，防止重复绑定）

    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener("OnWeaponChanged", Refresh);
        EnsureSlots();
        Refresh();
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener("OnWeaponChanged", Refresh);
        CloseAllPopups();
    }

    private void Start()
    {
        EnsureSlots();
        Refresh();
    }

    /// <summary>
    /// 收集槽位，并为每个槽位准备（或创建）用于显示武器图标的子 Image；
    /// 同时接线槽位点击事件与详情弹窗（弹窗是槽位下名为 WeaponPopup 的常驻子物体）
    /// </summary>
    void EnsureSlots()
    {
        slotRoots.Clear();
        slotIcons.Clear();
        slotFrames.Clear();
        slotPopups.Clear();
        iconCellSizes.Clear();

        if (slotsParent == null)
        {
            Transform grid = transform.Find("Grid");
            if (grid != null) slotsParent = grid;
            else slotsParent = transform;
        }

        int slotIndex = 0;
        foreach (Transform slot in slotsParent)
        {
            slotRoots.Add(slot);

            // 优先复用槽位下已有的第一个带 Image 的子物体作为图标（兼容手动摆放的占位图）；
            // 跳过详情弹窗子树（弹窗根也带 Image，不能当成武器图标）
            Image icon = null;
            foreach (Transform child in slot)
            {
                if (child.GetComponent<WeaponSlotPopup>() != null) continue;
                Image img = child.GetComponent<Image>();
                if (img != null)
                {
                    icon = img;
                    break;
                }
            }

            // 没有子图标则自动创建一个铺满槽位的 Image
            if (icon == null)
            {
                GameObject iconObj = new GameObject("WeaponIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObj.transform.SetParent(slot, false);
                RectTransform rt = iconObj.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                icon = iconObj.GetComponent<Image>();
            }

            icon.raycastTarget = false;
            icon.preserveAspect = true;
            slotIcons.Add(icon);

            // 槽位自身的 Image 作为档位配色边框：按武器档位染成 白/蓝/紫/红，空槽恢复原始颜色
            Image frame = slot.GetComponent<Image>();
            slotFrames.Add(frame);
            if (frame != null && !frameBaseColors.ContainsKey(frame))
            {
                frameBaseColors[frame] = frame.color;//只记录一次，避免把已染色的颜色当成原始色
            }

            // 槽位点击开合详情弹窗（按钮组件在场景里配置，这里只绑事件；EnsureSlots 会被多次调用，用集合防重复绑定）
            Button slotButton = slot.GetComponent<Button>();
            if (slotButton != null && !wiredSlotButtons.Contains(slotButton))
            {
                int capturedIndex = slotIndex;
                slotButton.onClick.AddListener(() => OnSlotClicked(capturedIndex));
                wiredSlotButtons.Add(slotButton);
            }

            // 详情弹窗是槽位下的常驻子物体 WeaponPopup，不是运行时临时生成的
            WeaponSlotPopup popup = null;
            Transform popupTransform = slot.Find("WeaponPopup");
            if (popupTransform != null)
            {
                popup = popupTransform.GetComponent<WeaponSlotPopup>();
            }
            if (popup != null)
            {
                popup.Init(slotIndex);
                //弹窗开合时同步刷新槽位高亮：打开的那个槽位才变白色
                popup.onOpened = UpdateSlotFrames;
                popup.onClosed = UpdateSlotFrames;
                popup.onCombined = OnCombined;
                popup.Close();
            }
            slotPopups.Add(popup);

            slotIndex++;
        }
    }

    /// <summary>
    /// 点击槽位：空槽不弹；同一槽位再点一次关闭；点其他槽位则切换
    /// </summary>
    void OnSlotClicked(int index)
    {
        if (index < 0 || index >= slotPopups.Count) return;

        // 空槽不弹窗，并把已打开的弹窗都关掉
        if (WeaponManager.Instance == null || WeaponManager.Instance.GetWeaponInSlot(index) == null)
        {
            CloseAllPopups();
            UpdateSlotFrames();
            return;
        }

        WeaponSlotPopup popup = slotPopups[index];
        if (popup == null) return;

        bool willOpen = !popup.gameObject.activeSelf;
        CloseAllPopups();
        if (willOpen) popup.Open();
        UpdateSlotFrames();
    }

    /// <summary>
    /// 合成成功后武器可能被补位到其他槽：关闭所有弹窗，并在新的槽位重新打开详情
    /// </summary>
    void OnCombined(int newSlotIndex)
    {
        CloseAllPopups();
        if (newSlotIndex < 0 || newSlotIndex >= slotPopups.Count) return;

        WeaponSlotPopup popup = slotPopups[newSlotIndex];
        if (popup != null) popup.Open();
        UpdateSlotFrames();
    }

    /// <summary>
    /// 关闭所有槽位弹窗（武器变化刷新、面板关闭时调用，避免显示过期数据）
    /// </summary>
    void CloseAllPopups()
    {
        foreach (WeaponSlotPopup popup in slotPopups)
        {
            if (popup != null) popup.Close();
        }
    }

    /// <summary>
    /// 刷新：按 WeaponManager 槽位状态显示/隐藏各槽位的武器图标
    /// </summary>
    public void Refresh()
    {
        if (slotIcons.Count == 0) EnsureSlots();
        if (WeaponManager.Instance == null) return;

        CloseAllPopups();//武器变化后弹窗数据已过期，全部关闭（合成成功后弹窗会自己重新打开）

        for (int i = 0; i < slotIcons.Count; i++)
        {
            GameObject weapon = WeaponManager.Instance.GetWeaponInSlot(i);
            Sprite iconSprite = GetWeaponIcon(i, weapon);

            // 暂停面板模式：空槽整体隐藏，只显示已有武器的格子（GridLayoutGroup 会自动从左边补齐）
            if (hideEmptySlots && i < slotRoots.Count)
                slotRoots[i].gameObject.SetActive(weapon != null);

            if (weapon != null && iconSprite != null)
            {
                slotIcons[i].sprite = iconSprite;
                // 武器栏图标与商店、开局选武器走同一套尺寸规则，同一把武器处处一样大
                GoodsIconLayout.FitToCell(slotIcons[i], GetIconCellSize(slotIcons[i]));
                slotIcons[i].gameObject.SetActive(true);
            }
            else
            {
                slotIcons[i].gameObject.SetActive(false);
            }
        }

        UpdateSlotFrames();
    }

    /// <summary>
    /// 图标所在格子的尺寸：优先取槽位（图标父物体）的尺寸并缓存，取不到时退回图标自身尺寸。
    /// 缓存是为了多次 Refresh 时不会把已经缩过的图标当成新的格子尺寸。
    /// </summary>
    Vector2 GetIconCellSize(Image icon)
    {
        if (iconCellSizes.TryGetValue(icon, out Vector2 cached) && cached.x > 0f && cached.y > 0f)
        {
            return cached;
        }

        RectTransform parent = icon.transform.parent as RectTransform;
        Vector2 cell = parent != null ? parent.rect.size : icon.rectTransform.rect.size;
        if (cell.x > 0f && cell.y > 0f)
        {
            iconCellSizes[icon] = cell;
        }
        return cell;
    }

    /// <summary>
    /// 槽位边框配色：只有当前打开详情弹窗的那个槽位染成白色（选中高亮）；
    /// 其余槽位按武器档位区分——II 蓝 / III 紫 / IV 红，I 级与空槽保持原始底色。
    /// </summary>
    void UpdateSlotFrames()
    {
        for (int i = 0; i < slotFrames.Count; i++)
        {
            Image frame = slotFrames[i];
            if (frame == null) continue;

            Color baseColor = frameBaseColors.ContainsKey(frame) ? frameBaseColors[frame] : Color.white;
            Color target = baseColor;

            bool selected = i < slotPopups.Count && slotPopups[i] != null && slotPopups[i].gameObject.activeSelf;
            if (selected)
            {
                target = Color.white;//白色只作为"选中"高亮
            }
            else if (WeaponManager.Instance != null)
            {
                int tier = WeaponManager.Instance.GetWeaponTier(i);
                if (tier > 0) target = WeaponBase.GetTierColor(tier);//I 级不染色
            }

            target.a = baseColor.a;//保留边框原本的透明度
            frame.color = target;
        }
    }

    /// <summary>
    /// 获取槽位武器的图标：优先用装备时记录的 Stats_Goods，否则从武器商品池反查
    /// </summary>
    Sprite GetWeaponIcon(int slotIndex, GameObject weapon)
    {
        if (weapon == null) return null;

        Stats_Goods goods = WeaponManager.Instance.GetWeaponGoodsInSlot(slotIndex);
        if (goods == null) goods = FindGoodsByWeapon(weapon);
        return goods != null ? goods.goodsIconImage : null;
    }

    /// <summary>
    /// 按武器预制体反查商品数据（兼容未记录 goods 的装备路径）
    /// </summary>
    Stats_Goods FindGoodsByWeapon(GameObject weapon)
    {
        if (weapon == null) return null;

        if (WeaponSelectManager.Instance != null)
        {
            foreach (var g in WeaponSelectManager.Instance.GetAvailableWeapons())
            {
                if (g != null && g.goodsGameObject == weapon) return g;
            }
        }
        if (ShopManager.Instance != null && ShopManager.Instance.allGoodsPool != null)
        {
            foreach (var g in ShopManager.Instance.allGoodsPool)
            {
                if (g != null && g.goodsGameObject == weapon) return g;
            }
        }
        return null;
    }
}
