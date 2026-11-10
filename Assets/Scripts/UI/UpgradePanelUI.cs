using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 升级选择面板 UI（复刻原版 Brotato 波次结束 4 选 1 增益界面）。
/// 面板与 4 张卡片全部在场景中预先搭好（Canvas/UpgradePanel，卡片名 UpgradeCard_0..3），
/// 本脚本不做任何实时生成：显示时只绑定引用并填充数据（图标/部位名/档位色/加成描述）。
/// 卡片子物体命名：TierBar / Icon / NameText / UpgradeLabel / StatIcon / DescText / SelectButton(ButtonText)
/// </summary>
public class UpgradePanelUI : MonoBehaviour
{
    [Header("卡片引用（留空则按 UpgradeCard_0..3 命名自动查找）")]
    public GameObject[] cards;

    [Header("刷新按钮（留空则按名字自动查找）")]
    [Tooltip("UpgradePanel 下的 RerollButton")]
    public Button rerollButton;
    [Tooltip("RerollButton 下的 RerollText，显示“刷新 - 价格”")]
    public Text rerollText;

    [Header("属性面板副本（留空则按 UpgradeStatsPanel 名字自动查找）")]
    [Tooltip("从商店属性面板复制到本面板内的副本，选卡后立即刷新显示")]
    public ShopStatsPanelUI statsPanel;

    // 档位颜色：白/蓝/紫/红
    static readonly Color[] TierColors = new Color[]
    {
        new Color(1f, 1f, 1f),
        new Color(0.35f, 0.62f, 1f),
        new Color(0.68f, 0.38f, 0.98f),
        new Color(0.98f, 0.28f, 0.28f),
    };

    const int CardCount = 4;
    const string CardPrefix = "UpgradeCard_";

    class CardView
    {
        public GameObject root;
        public Image tierBar;
        public Image icon;
        public Image statIcon;
        public Text nameText;
        public Text descText;
    }

    readonly CardView[] views = new CardView[CardCount];
    bool bound;

    /// <summary>获取档位颜色（0白/1蓝/2紫/3红）</summary>
    public static Color GetTierColor(int tier)
    {
        return TierColors[Mathf.Clamp(tier, 0, TierColors.Length - 1)];
    }

    private void OnEnable()
    {
        BindCards();
        RefreshCards();
    }

    private void Update()
    {
        // 复刻原版：升级面板上按 F 键可以直接刷新（与点击刷新按钮等价）
        if (Input.GetKeyDown(KeyCode.F)) OnRerollClicked();
    }

    /// <summary>
    /// 绑定 4 张卡片的子组件引用，并给 SelectButton 挂点击回调（只在首次显示时执行一次）
    /// </summary>
    void BindCards()
    {
        if (bound) return;
        bound = true;

        for (int i = 0; i < CardCount; i++)
        {
            GameObject cardGO = (cards != null && i < cards.Length && cards[i] != null)
                ? cards[i]
                : transform.Find(CardPrefix + i) != null ? transform.Find(CardPrefix + i).gameObject : null;

            if (cardGO == null)
            {
                Debug.LogError($"UpgradePanelUI：Canvas/UpgradePanel 下找不到卡片 {CardPrefix}{i}，请检查场景搭建");
                continue;
            }

            CardView view = new CardView { root = cardGO };

            Transform bar = cardGO.transform.Find("TierBar");
            if (bar != null) view.tierBar = bar.GetComponent<Image>();

            Transform icon = cardGO.transform.Find("Icon");
            if (icon != null) view.icon = icon.GetComponent<Image>();

            Transform statIcon = cardGO.transform.Find("StatIcon");
            if (statIcon != null) view.statIcon = statIcon.GetComponent<Image>();

            Transform nameText = cardGO.transform.Find("NameText");
            if (nameText != null) view.nameText = nameText.GetComponent<Text>();

            Transform descText = cardGO.transform.Find("DescText");
            if (descText != null) view.descText = descText.GetComponent<Text>();

            Transform button = cardGO.transform.Find("SelectButton");
            if (button != null)
            {
                Button btn = button.GetComponent<Button>();
                if (btn != null)
                {
                    int index = i;//闭包捕获
                    btn.onClick.AddListener(() => OnCardClicked(index));
                }
            }

            views[i] = view;
        }

        // 刷新按钮与价格文本
        if (rerollButton == null)
        {
            Transform rb = transform.Find("RerollButton");
            if (rb != null) rerollButton = rb.GetComponent<Button>();
        }
        if (rerollButton != null)
        {
            if (rerollText == null)
            {
                Transform rt = rerollButton.transform.Find("RerollText");
                if (rt != null) rerollText = rt.GetComponent<Text>();
            }
            rerollButton.onClick.RemoveAllListeners();
            rerollButton.onClick.AddListener(OnRerollClicked);
        }
        else
        {
            Debug.LogWarning("UpgradePanelUI：未找到刷新按钮 RerollButton，刷新功能不可用");
        }
    }

    /// <summary>
    /// 按 UpgradeManager 当前抽取结果填充 4 张卡（不足 4 张的卡隐藏）
    /// </summary>
    public void RefreshCards()
    {
        var manager = UpgradeManager.GetOrCreateInstance();
        IReadOnlyList<UpgradeManager.Offer> offers = manager.CurrentOffers;

        for (int i = 0; i < CardCount; i++)
        {
            CardView view = views[i];
            if (view == null || view.root == null) continue;

            bool hasOffer = offers != null && i < offers.Count && offers[i].stat != null;
            view.root.SetActive(hasOffer);
            if (!hasOffer) continue;

            UpgradeManager.Offer offer = offers[i];
            Stats_Upgrade stat = offer.stat;
            Color tierColor = GetTierColor(offer.tier);

            if (view.tierBar != null) view.tierBar.color = tierColor;
            if (view.nameText != null)
            {
                view.nameText.text = stat.displayName;
                view.nameText.color = tierColor;
            }
            if (view.descText != null) view.descText.text = stat.GetDescription(offer.tier);

            Sprite iconSprite = Resources.Load<Sprite>(stat.iconPath);
            if (view.icon != null)
            {
                view.icon.sprite = iconSprite;
                view.icon.enabled = iconSprite != null;
            }
            if (view.statIcon != null)
            {
                view.statIcon.sprite = iconSprite;
                view.statIcon.enabled = iconSprite != null;
            }
        }

        RefreshRerollButton();
    }

    /// <summary>
    /// 刷新按钮显示：更新价格文字，金币不足时按钮置灰并变红提示
    /// </summary>
    void RefreshRerollButton()
    {
        if (rerollButton == null) return;

        int price = UpgradeManager.GetOrCreateInstance().RerollPrice;
        MoneyManager money = MoneyManager.GetOrCreateInstance();
        int owned = money != null ? money.CurrentMoney : 0;

        if (rerollText != null)
        {
            rerollText.text = $"刷新 - {price}";
            rerollText.color = owned >= price ? Color.white : new Color(0.9f, 0.3f, 0.3f, 1f);
        }

        // 金币不足时按钮保留可点（点了会给提示），因此这里只做视觉提示不改 interactable
    }

    /// <summary>
    /// 点击刷新（或按 F）：花金币重抽 4 张卡，不消耗升级次数
    /// </summary>
    void OnRerollClicked()
    {
        var manager = UpgradeManager.GetOrCreateInstance();
        if (!manager.HasPendingUpgrades) return;

        if (manager.TryReroll())
        {
            AudioManager.PlaySfx("buy");
            RefreshCards();
        }
        else
        {
            AudioManager.PlaySfx("cant_buy");
            RefreshRerollButton();
        }
    }

    /// <summary>
    /// 让右侧属性面板副本立即反映刚应用的加成（副本与 4 张卡片同时显示）
    /// </summary>
    void RefreshStatsPanel()
    {
        if (statsPanel == null)
        {
            Transform t = transform.Find("UpgradeStatsPanel");
            if (t != null) statsPanel = t.GetComponent<ShopStatsPanelUI>();
        }
        if (statsPanel != null) statsPanel.RefreshStats();
    }

    /// <summary>
    /// 点击选择按钮：消耗一次升级；还有剩余则刷新显示新一轮，选完由 UpgradeManager 通知 MyUIManager 开商店
    /// </summary>
    void OnCardClicked(int index)
    {
        var manager = UpgradeManager.GetOrCreateInstance();
        if (index < 0 || index >= manager.CurrentOffers.Count) return;

        AudioManager.PlaySfx("ui_click");
        manager.PickOffer(index);
        RefreshStatsPanel();//属性面板立即反映刚应用的加成

        // 还有剩余升级次数：PickOffer 内部已重抽，这里刷新卡片显示
        if (manager.HasPendingUpgrades)
        {
            RefreshCards();
        }
    }
}
