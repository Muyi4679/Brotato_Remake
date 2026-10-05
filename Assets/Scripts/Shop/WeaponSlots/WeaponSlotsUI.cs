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

    private readonly List<Image> slotIcons = new List<Image>();//每个槽位的图标 Image（槽位物体的子物体）

    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener("OnWeaponChanged", Refresh);
        EnsureSlots();
        Refresh();
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener("OnWeaponChanged", Refresh);
    }

    private void Start()
    {
        EnsureSlots();
        Refresh();
    }

    /// <summary>
    /// 收集槽位，并为每个槽位准备（或创建）用于显示武器图标的子 Image
    /// </summary>
    void EnsureSlots()
    {
        slotIcons.Clear();

        if (slotsParent == null)
        {
            Transform grid = transform.Find("Grid");
            if (grid != null) slotsParent = grid;
            else slotsParent = transform;
        }

        foreach (Transform slot in slotsParent)
        {
            // 优先复用槽位下已有的第一个带 Image 的子物体作为图标（兼容手动摆放的占位图）
            Image icon = null;
            foreach (Transform child in slot)
            {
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
        }
    }

    /// <summary>
    /// 刷新：按 WeaponManager 槽位状态显示/隐藏各槽位的武器图标
    /// </summary>
    public void Refresh()
    {
        if (slotIcons.Count == 0) EnsureSlots();
        if (WeaponManager.Instance == null) return;

        for (int i = 0; i < slotIcons.Count; i++)
        {
            GameObject weapon = WeaponManager.Instance.GetWeaponInSlot(i);
            Sprite iconSprite = GetWeaponIcon(i, weapon);

            if (weapon != null && iconSprite != null)
            {
                slotIcons[i].sprite = iconSprite;
                slotIcons[i].gameObject.SetActive(true);
            }
            else
            {
                slotIcons[i].gameObject.SetActive(false);
            }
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
