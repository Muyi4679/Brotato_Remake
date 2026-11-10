using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ShopSlot : MonoBehaviour//商店槽位脚本
{
    [Header("基础UI")]
    public Image icon;
    public Text nameText;
    public Text priceText;
    public Text goodTypeText;
    public Button buyBtn;
    public Text descriptionText;

    [Header("属性文本组（Grid里的每个Text）")]
    public Text[] statTexts;

    [Header("档位背景")]
    [Tooltip("商品图标下的小背景，留空时自动取图标 Icon 的父物体 Image")]
    public Image iconBackground;

    [Header("锁定")]
    [Tooltip("锁定按钮（场景中槽位的子物体）")]
    public Button lockButton;

    Text lockBtnText;//锁定按钮上的文本
    bool isLocked;//锁定后刷新不会替换本槽商品（跨回合同样保留）

    // 与“出发”按钮一致的黑色半透明圆角底（UISprite，Sliced）
    static readonly Color departBtnColor = new Color(0f, 0f, 0f, 0.7058824f);
    static readonly Color lockTextNormal = new Color(0.85f, 0.85f, 0.85f, 1f);
    static readonly Color lockTextLocked = new Color(1f, 0.85f, 0.45f, 1f);//已锁定时文本偏暖色
    static readonly Color lockIconNormal = new Color(0.6f, 0.6f, 0.6f, 1f);
    static readonly Color lockIconLocked = Color.white;

    Image lockIcon;//锁定按钮最左侧的锁图标

    /// <summary>
    /// 本槽是否被玩家锁定
    /// </summary>
    public bool IsLocked { get { return isLocked; } }

    private Stats_Goods _goods;
    private int index;
    private int _tier;//本槽商品的档位（0=I 级）
    private int _price;//本槽商品的实际售价（高级货更贵）

    Color backgroundOriginalColor = Color.white;//图标背景的原始颜色（I 级商品恢复用）
    bool backgroundColorCached;

    Text buyBtnText;//购买按钮上的文本
    Color buyBtnOriginalColor = Color.white;//购买按钮文本的原始颜色（钱够时恢复）
    static readonly Color unableColor = Color.red;//金钱不足时文本显示的红色

    private void Awake()
    {
        ApplyDepartButtonStyle();
        CacheLockRefs();
        CacheBuyBtnText();
        CacheIconBackground();
        ApplyIconLayout();
    }

    // 图标框统一按"格子较短边 × GoodsIconLayout.CellFill"，与开局选武器卡片保持一致
    void ApplyIconLayout()
    {
        if (icon == null) return;
        RectTransform cell = icon.transform.parent as RectTransform;
        GoodsIconLayout.FitToCell(icon, cell != null ? cell.rect.size : Vector2.zero);
    }

    // 缓存图标小背景及其原始颜色（该背景固定是图标 Icon 的父物体 GoodsImageBackground）
    void CacheIconBackground()
    {
        if (iconBackground == null && icon != null && icon.transform.parent != null)
        {
            iconBackground = icon.transform.parent.GetComponent<Image>();
        }
        if (iconBackground != null && !backgroundColorCached)
        {
            backgroundOriginalColor = iconBackground.color;
            backgroundColorCached = true;
        }
    }

    /// <summary>
    /// 高级货只给图标小背景染色，一眼能看出是高级商品：I 级恢复原背景，
    /// II/III/IV 级分别染蓝/紫/红，并提高不透明度让色块更醒目（原背景只有 20% 透明度）。
    /// </summary>
    void ApplyTierBackground(int tier)
    {
        CacheIconBackground();
        if (iconBackground == null) return;

        if (tier <= 0)
        {
            iconBackground.color = backgroundOriginalColor;
            return;
        }

        Color tierColor = WeaponBase.GetTierColor(tier);
        const float dim = 0.6f;//压暗系数：色相明显但不会亮到盖住图标
        const float tierAlpha = 0.55f;//高级货背景更实，避免原来 20% 透明度太淡看不出颜色
        iconBackground.color = new Color(tierColor.r * dim, tierColor.g * dim, tierColor.b * dim, tierAlpha);
    }

    // 把购买按钮改成与“出发”按钮一致的黑色半透明圆角样式
    void ApplyDepartButtonStyle()
    {
        if (buyBtn == null) return;
        Image buyImg = buyBtn.GetComponent<Image>();
        if (buyImg != null) buyImg.color = departBtnColor;
    }

    // 锁定按钮已作为槽位子物体放在场景里，这里只取它下面的锁图标与文本引用
    void CacheLockRefs()
    {
        if (lockButton == null)
        {
            Debug.LogWarning("ShopSlot: 未绑定锁定按钮（LockButton）", this);
            return;
        }

        Transform iconT = lockButton.transform.Find("LockIcon");
        if (iconT != null) lockIcon = iconT.GetComponent<Image>();

        Transform labelT = lockButton.transform.Find("Label");
        if (labelT != null) lockBtnText = labelT.GetComponent<Text>();
        if (lockBtnText == null) lockBtnText = lockButton.GetComponentInChildren<Text>(true);

        UpdateLockVisual();
    }

    void OnClickLock()
    {
        AudioManager.PlaySfx("ui_click");
        SetLocked(!isLocked);
    }

    /// <summary>
    /// 设置锁定状态并刷新按钮外观（ShopManager 在商品被买走后也会调用它解除锁定）
    /// </summary>
    public void SetLocked(bool locked)
    {
        isLocked = locked;
        UpdateLockVisual();
    }

    void UpdateLockVisual()
    {
        if (lockBtnText != null)
        {
            lockBtnText.text = isLocked ? "已锁定" : "锁定";
            lockBtnText.color = isLocked ? lockTextLocked : lockTextNormal;
        }
        if (lockIcon != null)
        {
            lockIcon.color = isLocked ? lockIconLocked : lockIconNormal;
        }
    }

    // 缓存购买按钮上的文本及其在场景中配置的原始颜色（槽位未激活时也允许兜底延迟获取）
    void CacheBuyBtnText()
    {
        if (buyBtnText == null && buyBtn != null)
        {
            buyBtnText = buyBtn.GetComponentInChildren<Text>(true);
            if (buyBtnText != null) buyBtnOriginalColor = buyBtnText.color;
        }
    }

    private void OnEnable()
    {
        // 点击购买只广播购买请求（携带槽位序号），由 ShopManager 监听处理，槽位不直接引用商店管理器
        buyBtn.onClick.AddListener(OnClickBuy);
        if (lockButton != null)
        {
            lockButton.onClick.RemoveListener(OnClickLock);
            lockButton.onClick.AddListener(OnClickLock);
        }
    }

    private void OnDisable()
    {
        buyBtn.onClick.RemoveListener(OnClickBuy);
        if (lockButton != null) lockButton.onClick.RemoveListener(OnClickLock);
    }

    private void OnClickBuy()
    {
        EventCenter.GetInstance().EventTrigger<int>("RequestBuyGoods", index);
    }

    /// <summary>
    /// 按本槽商品价格单独判定购买按钮文本颜色：当前金钱买不起本商品时变红，买得起恢复原色
    /// </summary>
    public void UpdateBuyAffordColor(int currentMoney)
    {
        CacheBuyBtnText();
        if (buyBtnText == null || _goods == null) return;
        buyBtnText.color = currentMoney < _price ? unableColor : buyBtnOriginalColor;
    }

    /// <summary>
    /// 铺货：goods 商品本体，tier 档位（0=I 级），price 该档位的实际售价
    /// </summary>
    public void SetGoods(Stats_Goods goods, int index, bool isSold, int tier, int price)
    {
        _goods = goods;
        this.index = index;
        _tier = Mathf.Clamp(tier, 0, WeaponBase.MaxTier);
        _price = price;

        icon.sprite = _goods.goodsIconImage;
        ApplyIconLayout();
        // 高级货在名字后面用对应档位颜色标出等级（I 级不标，避免货架太花）
        nameText.text = _tier > 0
            ? $"{_goods.goodsName} <color=#{ColorUtility.ToHtmlStringRGB(WeaponBase.GetTierColor(_tier))}>{WeaponBase.TierNames[_tier]}</color>"
            : _goods.goodsName;
        priceText.text = _price.ToString();
        // 购买按钮上的文本也直接显示本商品需要的钱数
        CacheBuyBtnText();
        if (buyBtnText != null) buyBtnText.text = _price.ToString();
        SetGoodsType(goods);

        // 高级货整块背景染色，普通货恢复原背景
        ApplyTierBackground(_tier);

        // 底部描述只作为效果补充：没有描述的商品（纯数值/武器）整块隐藏
        if (descriptionText != null)
        {
            bool showDescription = !string.IsNullOrEmpty(_goods.description);
            descriptionText.gameObject.SetActive(showDescription);
            if (showDescription) descriptionText.text = _goods.description;
        }
        //buyBtn.interactable = !isSold;

        // 动态显示属性（按实际档位取值：高级武器的伤害/道具的加成都是放大后的）
        UpdateStatsUI(goods.GetStatsList(_tier));

        // 购买按钮的红/原色由 ShopManager 在铺货后按当前金钱统一刷新，槽位自身不查询金钱管理器
    }

    void SetGoodsType(Stats_Goods goods)
    {
        string typeName;
        switch (goods.goodItemClass)
        {
            case ItemClass.Weapon:
                typeName = "武器";
                break;
            case ItemClass.Item:
                typeName = "道具";
                break;
            case ItemClass.Pet:
                typeName = "宠物";
                break;
            case ItemClass.Structure:
                typeName = "建筑物";
                break;
            case ItemClass.Character:
                typeName = "角色";
                break;
            default:
                typeName = "";
                break;
        }

        // 类型文字后标出档位（角色商品固定 I 级，不标）
        goodTypeText.text = _tier > 0 ? $"{typeName} · {WeaponBase.TierNames[_tier]}" : typeName;
    }

    // 动态设置每个属性+描述
    void UpdateStatsUI(List<string> stats)
    {
        foreach (var t in statTexts) t.gameObject.SetActive(false);

        for (int i = 0; i < stats.Count; i++)
        {
            if (i >= statTexts.Length) break;
            statTexts[i].text = stats[i];
            statTexts[i].gameObject.SetActive(true);
        }
    }



}
