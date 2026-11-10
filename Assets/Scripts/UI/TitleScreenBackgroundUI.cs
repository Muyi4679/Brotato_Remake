using UnityEngine;

/// <summary>
/// 主菜单标题界面背景（复刻 Brotato 标题界面）。
/// 6 层图片已经按兄弟节点顺序摆在 TestPanel 下，这里只负责两层雾气的水平漂移：
/// 原版是 6 秒一个来回，左右各 75px（图片比屏幕宽 150px，正好够位移）。
/// </summary>
public class TitleScreenBackgroundUI : MonoBehaviour
{
    [Header("雾气层（留空则不动）")]
    [SerializeField] RectTransform mistBack;
    [SerializeField] RectTransform mistFront;

    [Header("漂移参数")]
    [SerializeField] float scrollRange = 75f;
    [SerializeField] float scrollDuration = 6f;

    Vector2 backBase;
    Vector2 frontBase;

    void Awake()
    {
        if (mistBack != null) backBase = mistBack.anchoredPosition;
        if (mistFront != null) frontBase = mistFront.anchoredPosition;
    }

    void Update()
    {
        float t = Time.unscaledTime / Mathf.Max(0.01f, scrollDuration);
        float cos = Mathf.Cos(t * Mathf.PI * 2f);

        // 前后两层反向漂移，形成视差
        if (mistBack != null) mistBack.anchoredPosition = backBase + new Vector2(-scrollRange * cos, 0f);
        if (mistFront != null) mistFront.anchoredPosition = frontBase + new Vector2(scrollRange * cos, 0f);
    }
}
