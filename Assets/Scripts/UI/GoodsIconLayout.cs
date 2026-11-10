using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商品/武器图标的统一尺寸规则：
/// 同一个图标在任何界面都用同一个像素尺寸显示——图标“可见内容”（不透明部分）最大边固定为 IconContentSize，
/// 再按各图自身的透明留白反推图标框大小。这样商店槽位、开局选武器里同一把武器看起来完全一样大。
/// </summary>
public static class GoodsIconLayout
{
    /// <summary>图标可见内容最大边的目标像素尺寸（所有界面统一）</summary>
    public const float IconContentSize = 168f;

    /// <summary>图标框最多占格子较短边的比例，防止小格子里图标顶到边</summary>
    const float MaxCellFill = 0.86f;

    /// <summary>每个精灵的可见内容占比缓存（值 = 内容最大边 / 贴图边长）</summary>
    static readonly Dictionary<Sprite, float> contentRatioCache = new Dictionary<Sprite, float>();

    /// <summary>按格子尺寸把图标框居中摆好，并按图标自身留白补偿大小</summary>
    public static void FitToCell(Image icon, Vector2 cellSize)
    {
        if (icon == null) return;

        icon.preserveAspect = true;

        float cellSide = Mathf.Min(cellSize.x, cellSize.y);
        if (cellSide <= 0f) return;

        // 内容尺寸固定，格子太小才等比收一点；留白越多，框就要越大
        float contentSize = Mathf.Min(IconContentSize, cellSide * MaxCellFill);
        float ratio = GetContentRatio(icon.sprite);
        float box = contentSize / ratio;

        RectTransform rt = icon.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.one * box;
    }

    /// <summary>
    /// 取精灵不透明内容的最大边占比：用 Tight 网格顶点算出内容包围盒，
    /// 再除以精灵像素尺寸。网格是整块矩形（FullRect）或取不到时按 100% 处理。
    /// </summary>
    static float GetContentRatio(Sprite sprite)
    {
        if (sprite == null) return 1f;
        if (contentRatioCache.TryGetValue(sprite, out float cached)) return cached;

        float ratio = 1f;
        Vector2[] verts = sprite.vertices;
        Rect rect = sprite.rect;
        float ppu = sprite.pixelsPerUnit;

        if (verts != null && verts.Length > 0 && rect.width > 0f && rect.height > 0f && ppu > 0f)
        {
            Vector2 min = verts[0];
            Vector2 max = verts[0];
            for (int i = 1; i < verts.Length; i++)
            {
                min = Vector2.Min(min, verts[i]);
                max = Vector2.Max(max, verts[i]);
            }

            Vector2 contentSize = max - min;
            ratio = Mathf.Max(contentSize.x / (rect.width / ppu), contentSize.y / (rect.height / ppu));
            ratio = Mathf.Clamp(ratio, 0.3f, 1f);
        }

        contentRatioCache[sprite] = ratio;
        return ratio;
    }
}
