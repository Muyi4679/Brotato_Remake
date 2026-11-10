using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 暂停面板底部的波次进度条：一排圆点对应总波数。
/// 已过的波染黄、当前波染黄并放大、未到的波保持白色。
/// 标题复用挪下来的 WaveTitle，只显示"第 N 波"（难度前缀等以后做了难度系统再加）。
/// 圆点和数字在场景里摆好（Dot_1..Dot_N），脚本按名字找子刷新；
/// 超出 totalWaves 的圆点/数字会自动隐藏，可见圆点按总波数重新均分整条进度条。
/// </summary>
public class WaveProgressBarUI : MonoBehaviour
{
    [Tooltip("总波数（进度条只显示这么多个圆点）")]
    public int totalWaves = 10;

    [Tooltip("已过波次圆点颜色")]
    public Color doneColor = new Color(0.95f, 0.75f, 0.1f, 1f);

    [Tooltip("当前波次圆点颜色")]
    public Color currentColor = new Color(1f, 0.85f, 0.15f, 1f);

    [Tooltip("未到波次圆点颜色")]
    public Color todoColor = new Color(1f, 1f, 1f, 0.9f);

    Text titleText;
    Image[] dots;
    RectTransform[] dotRects;

    void Awake()
    {
        Collect();
    }

    void OnEnable()
    {
        Refresh();
    }

    void Collect()
    {
        Transform t = transform.Find("WaveTitle");
        if (t != null) titleText = t.GetComponent<Text>();

        dots = new Image[totalWaves];
        dotRects = new RectTransform[totalWaves];
        for (int i = 0; i < totalWaves; i++)
        {
            Transform d = transform.Find($"Dot_{i + 1}");
            if (d != null)
            {
                dots[i] = d.GetComponent<Image>();
                dotRects[i] = d as RectTransform;
            }
        }

        LayoutDots();
    }

    /// <summary>
    /// 按 totalWaves 重新均分圆点：以场景中 Dot_1 和编号最大的圆点为左右边界，
    /// 隐藏超出的圆点与数字，并让 Num_n 对齐到第 n 个圆点正下方。
    /// </summary>
    void LayoutDots()
    {
        RectTransform firstDot = transform.Find("Dot_1") as RectTransform;
        if (firstDot == null) return;

        // 找到场景里摆的最大圆点编号，用它作为右边界（这样从 20 波改成 10 波仍占满整条进度条）
        int maxDotIndex = 0;
        for (int i = 0; i < transform.childCount; i++)
        {
            if (TryParseIndex(transform.GetChild(i).name, "Dot_", out int index) && index > maxDotIndex)
                maxDotIndex = index;
        }
        if (maxDotIndex < 2) return;

        RectTransform lastDot = transform.Find($"Dot_{maxDotIndex}") as RectTransform;
        if (lastDot == null) return;

        float startX = firstDot.anchoredPosition.x;
        float endX = lastDot.anchoredPosition.x;
        float step = totalWaves > 1 ? (endX - startX) / (totalWaves - 1) : 0f;

        for (int i = 0; i < maxDotIndex; i++)
        {
            Transform dot = transform.Find($"Dot_{i + 1}");
            if (dot == null) continue;

            if (i >= totalWaves)
            {
                dot.gameObject.SetActive(false);
                continue;
            }

            dot.gameObject.SetActive(true);
            RectTransform dotRect = dot as RectTransform;
            if (dotRect != null)
                dotRect.anchoredPosition = new Vector2(startX + step * i, dotRect.anchoredPosition.y);
        }

        // 数字只显示 5、10、15... 这些刻度，超出总波数的隐藏，其余对齐到对应圆点
        for (int i = 0; i < maxDotIndex; i++)
        {
            Transform num = transform.Find($"Num_{i + 1}");
            if (num == null) continue;

            if (i >= totalWaves)
            {
                num.gameObject.SetActive(false);
                continue;
            }

            RectTransform numRect = num as RectTransform;
            if (numRect != null && i < dotRects.Length && dotRects[i] != null)
                numRect.anchoredPosition = new Vector2(dotRects[i].anchoredPosition.x, numRect.anchoredPosition.y);
        }
    }

    static bool TryParseIndex(string name, string prefix, out int index)
    {
        index = 0;
        if (!name.StartsWith(prefix)) return false;
        return int.TryParse(name.Substring(prefix.Length), out index);
    }

    public void Refresh()
    {
        int wave = LevelManager.Instance != null ? LevelManager.Instance.GetCurrentWaveNumber() : 0; // 0 基
        if (titleText != null) titleText.text = $"第 {wave + 1} 波";

        if (dots == null) Collect();
        for (int i = 0; i < dots.Length; i++)
        {
            if (dots[i] == null) continue;
            bool isCurrent = i == wave;
            dots[i].color = i < wave ? doneColor : (isCurrent ? currentColor : todoColor);
            if (dotRects[i] != null)
                dotRects[i].localScale = isCurrent ? new Vector3(1.7f, 1.7f, 1f) : Vector3.one;
        }
    }
}
