using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 武器槽详情弹窗：作为槽位的子物体常驻场景（不临时生成），点击槽位时开合。
/// 显示武器图标 / 名称 / 档位 / 数值，并提供 合成 / 回收 / 取消 三个操作：
/// - 合成：存在另一把同款同档武器时可用，免费把本槽武器升为高一档；
/// - 回收：移除武器并返还当前档位价格 25% 的金钱；
/// - 取消：关闭弹窗。
/// </summary>
public class WeaponSlotPopup : MonoBehaviour
{
    [Header("绑定（场景内接线）")]
    public Image iconImage;
    public Text nameText;
    public Text tierText;
    public Text statsText;
    public Button combineButton;
    public Text combineText;
    public Button recycleButton;
    public Text recycleText;
    public Button cancelButton;

    int slotIndex = -1;

    /// <summary>
    /// 弹窗被关闭时通知外部（取消按钮、切换到其他槽位等），让武器栏同步取消该槽位的选中高亮
    /// </summary>
    public System.Action onClosed;
    /// <summary>
    /// 弹窗成功打开时通知外部，让武器栏把对应槽位高亮成白色
    /// </summary>
    public System.Action onOpened;
    /// <summary>
    /// 合成成功后通知外部新的武器槽下标（合成会让武器向前补位，槽位可能变化）
    /// </summary>
    public System.Action<int> onCombined;

    void Awake()
    {
        if (combineButton != null) combineButton.onClick.AddListener(OnCombineClicked);
        if (recycleButton != null) recycleButton.onClick.AddListener(OnRecycleClicked);
        if (cancelButton != null) cancelButton.onClick.AddListener(Close);
    }

    /// <summary>
    /// 记录本弹窗对应的武器槽下标（由 WeaponSlotsUI 初始化时注入）
    /// </summary>
    public void Init(int index)
    {
        slotIndex = index;
    }

    /// <summary>
    /// 打开弹窗；槽位无武器时打开失败并返回 false
    /// </summary>
    public bool Open()
    {
        if (!Fill()) return false;//槽位无武器时 Fill 失败，不亮出弹窗
        gameObject.SetActive(true);
        if (onOpened != null) onOpened();
        return true;
    }

    public void Close()
    {
        if (!gameObject.activeSelf) return;//本来就关着就不重复通知，避免无谓的高亮刷新
        gameObject.SetActive(false);
        if (onClosed != null) onClosed();
    }

    /// <summary>
    /// 按槽位当前武器填充弹窗内容。槽位为空时关闭弹窗并返回 false
    /// </summary>
    bool Fill()
    {
        if (WeaponManager.Instance == null || slotIndex < 0) { Close(); return false; }

        GameObject weaponPrefab = WeaponManager.Instance.GetWeaponInSlot(slotIndex);
        WeaponBase instance = WeaponManager.Instance.GetWeaponInstance(slotIndex);
        if (weaponPrefab == null || instance == null) { Close(); return false; }

        int tier = instance.Tier;
        Stats_Goods goods = WeaponManager.Instance.GetWeaponGoodsInSlot(slotIndex);

        if (iconImage != null)
        {
            Sprite sprite = goods != null ? goods.goodsIconImage : null;
            iconImage.sprite = sprite;
            iconImage.preserveAspect = true;
            iconImage.enabled = sprite != null;
        }
        if (nameText != null)
        {
            nameText.text = goods != null && !string.IsNullOrEmpty(goods.goodsName)
                ? goods.goodsName
                : weaponPrefab.name;
        }
        if (tierText != null)
        {
            tierText.text = $"等级 {WeaponBase.TierNames[Mathf.Clamp(tier, 0, WeaponBase.MaxTier)]}";
            tierText.color = WeaponBase.GetTierColor(tier);//等级文字用档位配色：I 白 / II 蓝 / III 紫 / IV 红
        }
        if (statsText != null) statsText.text = BuildStatsText(instance);

        // 合成按钮：只有存在同款同档的搭档槽时才显示；没有可合成的对象（或已满级）就整个按钮隐藏
        bool canCombine = WeaponManager.Instance.CanCombine(slotIndex);
        if (combineButton != null) combineButton.gameObject.SetActive(canCombine);
        if (canCombine && combineText != null)
        {
            combineText.text = $"合成 → {WeaponBase.TierNames[Mathf.Clamp(tier + 1, 0, WeaponBase.MaxTier)]}";
        }

        // 回收按钮：实时显示返还金额
        if (recycleText != null) recycleText.text = $"回收 +{instance.RecycleRefund}";
        return true;
    }

    /// <summary>
    /// 按武器类型生成数值文本：远程显示 伤害/冷却/范围/弹数/贯通，近战显示 伤害/冷却/范围/扇形
    /// </summary>
    string BuildStatsText(WeaponBase wb)
    {
        StringBuilder sb = new StringBuilder();

        if (wb is Weapon_Ranged ranged)
        {
            sb.AppendLine($"伤害: {ranged.AttackPower}");
            sb.AppendLine($"冷却: {ranged.FireRate:0.##}s");
            sb.AppendLine($"范围: {ranged.FireDistance:0.#}");
            sb.AppendLine($"弹数: {ranged.BulletCount}");
            sb.Append($"贯通: {ranged.PierceCount}");
        }
        else if (wb is Weapon_Melee melee)
        {
            sb.AppendLine($"伤害: {melee.AttackPower}");
            sb.AppendLine($"冷却: {melee.FireRate:0.##}s");
            sb.AppendLine($"范围: {melee.FireDistance:0.#}");
            sb.Append($"扇形: {melee.GetArcAngle():0}°");
        }
        else
        {
            sb.AppendLine($"冷却: {wb.FireRate:0.##}s");
            sb.Append($"范围: {wb.FireDistance:0.#}");
        }
        return sb.ToString();
    }

    void OnCombineClicked()
    {
        if (WeaponManager.Instance == null) return;
        if (WeaponManager.Instance.TryCombine(slotIndex, out int newSlotIndex))
        {
            // 合成后武器会向前补位，可能已经不在本槽：交给武器栏在正确的槽位重新打开弹窗
            if (onCombined != null)
            {
                onCombined(newSlotIndex);
            }
            else if (newSlotIndex == slotIndex)
            {
                Open();//没有外部接管时，仅当武器仍在本槽才直接重新打开
            }
        }
        else
        {
            Fill();//合成条件变化（比如搭档槽刚被回收），刷新按钮可用性
        }
    }

    void OnRecycleClicked()
    {
        if (WeaponManager.Instance == null) return;
        WeaponManager.Instance.RecycleWeapon(slotIndex);
        Close();
    }
}
