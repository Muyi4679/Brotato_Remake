using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 道具/角色详情弹窗：点道具栏格子时显示图标、名称、类型、属性与效果描述。
/// 纯展示面板，没有任何操作按钮；点击面板本身即关闭。
/// 每个格子下各挂一个实例（场景里由 ShopItemBarUI 引用）。
/// </summary>
public class ItemInfoPopup : MonoBehaviour
{
    [Header("绑定（场景内接线）")]
    public Image iconImage;
    public Text nameText;
    public Text typeText;
    public Text statsText;
    public Text descriptionText;

    void Awake()
    {
        // 面板根节点上的按钮只负责关闭，不显示任何外观变化
        // 初始隐藏由场景里的 m_IsActive: 0 负责；首次显示时 Awake 才补上关闭监听
        Button closeButton = GetComponent<Button>();
        if (closeButton != null) closeButton.onClick.AddListener(Hide);
    }

    /// <summary>
    /// 显示某个商品的详情；传 null 时直接关闭
    /// </summary>
    public void Show(Stats_Goods goods)
    {
        if (goods == null) { Hide(); return; }

        SetIcon(goods.goodsIconImage);
        SetHeader(goods.goodsName, GetClassName(goods.goodItemClass));
        SetStats(goods.GetStatsList());
        SetDescription(goods.description);
        Reveal();
    }

    /// <summary>
    /// 显示当前土豆角色的详情（角色不是商品，数值取自角色资产）
    /// </summary>
    public void ShowCharacter(Stats_Player stats, Sprite icon, string description)
    {
        if (stats == null) { Hide(); return; }

        SetIcon(icon);
        string title = string.IsNullOrEmpty(stats.displayName) ? stats.StatID : stats.displayName;
        SetHeader(title, "角色");
        SetStats(BuildCharacterStats(stats));
        SetDescription(description);
        Reveal();
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    void SetIcon(Sprite sprite)
    {
        if (iconImage == null) return;
        iconImage.sprite = sprite;
        iconImage.preserveAspect = true;
        iconImage.enabled = sprite != null;
    }

    void SetHeader(string title, string className)
    {
        if (nameText != null) nameText.text = title;
        if (typeText != null) typeText.text = className;
    }

    void SetStats(List<string> lines)
    {
        if (statsText == null) return;
        StringBuilder sb = new StringBuilder();
        foreach (string line in lines)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(line);
        }
        statsText.text = sb.ToString();
    }

    void SetDescription(string text)
    {
        if (descriptionText == null) return;
        bool hasDescription = !string.IsNullOrEmpty(text);
        descriptionText.gameObject.SetActive(hasDescription);
        if (hasDescription) descriptionText.text = text;
    }

    void Reveal()
    {
        gameObject.SetActive(true);
        SyncCanvasScale();
        ClampInsideCanvas();
    }

    /// <summary>
    /// 弹窗上的嵌套 Canvas 用于盖住同栏其它格子，但它不会继承根 Canvas 的缩放；
    /// 这里同步根 Canvas 的 scaleFactor，保证面板尺寸与武器弹窗一致
    /// </summary>
    void SyncCanvasScale()
    {
        Canvas self = GetComponent<Canvas>();
        Canvas root = FindRootCanvas(transform);
        if (self == null || root == null || self == root) return;
        self.scaleFactor = root.scaleFactor;
    }

    /// <summary>
    /// 弹窗贴着格子摆放，靠屏幕边的格子会把面板顶出画面；显示时把它整体挪回画布范围内
    /// </summary>
    void ClampInsideCanvas()
    {
        Canvas canvas = FindRootCanvas(transform);
        if (canvas == null) return;

        RectTransform canvasRect = (RectTransform)canvas.transform;
        RectTransform rect = (RectTransform)transform;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRect, rect);
        Rect area = canvasRect.rect;
        const float margin = 8f;

        Vector2 delta = Vector2.zero;
        if (bounds.min.x < area.xMin + margin) delta.x = area.xMin + margin - bounds.min.x;
        else if (bounds.max.x > area.xMax - margin) delta.x = area.xMax - margin - bounds.max.x;
        if (bounds.min.y < area.yMin + margin) delta.y = area.yMin + margin - bounds.min.y;
        else if (bounds.max.y > area.yMax - margin) delta.y = area.yMax - margin - bounds.max.y;

        if (delta.x != 0f || delta.y != 0f) rect.anchoredPosition += delta;
    }

    static Canvas FindRootCanvas(Transform t)
    {
        t = t.parent;
        while (t != null)
        {
            Canvas c = t.GetComponent<Canvas>();
            if (c != null && c.isRootCanvas) return c;
            t = t.parent;
        }
        return null;
    }

    static List<string> BuildCharacterStats(Stats_Player data)
    {
        List<string> stats = new List<string>();
        if (data == null) return stats;

        stats.Add($"生命:<color=white>{data.maxHealth}</color>");
        stats.Add($"移速:<color=white>{data.moveSpeed}</color>");
        if (data.attackSpeed != 0f)
            stats.Add($"攻速:<color=white>{data.attackSpeed * 100f:0.#}%</color>");
        if (data.range != 0f)
            stats.Add($"范围:<color=white>{data.range}</color>");
        if (data.hpRegeneration != 0f)
            stats.Add($"再生:<color=white>{data.hpRegeneration}/s</color>");
        if (data.percentDamage != 0f)
            stats.Add($"伤害:<color=white>{data.percentDamage * 100f:0.#}%</color>");
        return stats;
    }

    static string GetClassName(ItemClass itemClass)
    {
        switch (itemClass)
        {
            case ItemClass.Weapon: return "武器";
            case ItemClass.Item: return "道具";
            case ItemClass.Pet: return "宠物";
            case ItemClass.Structure: return "建筑物";
            case ItemClass.Character: return "角色";
            default: return "";
        }
    }
}
