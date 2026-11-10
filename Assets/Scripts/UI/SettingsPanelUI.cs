using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 设置面板（暂停菜单 → 设置）：四个音量项以「标签 + 滑条 + 百分比」的形式展示，实时生效并持久化。
/// 子控件全部按名字查找（Title / Label_Music / Slider_Music / Text_MusicValue /
/// Label_Sfx / Slider_Sfx / Text_SfxValue / Btn_Close），无需序列化引用。
/// </summary>
public class SettingsPanelUI : MonoBehaviour
{
    Slider musicSlider;
    Slider sfxSlider;
    Text musicValueText;
    Text sfxValueText;

    void Awake()
    {
        musicValueText = FindText("Text_MusicValue");
        sfxValueText = FindText("Text_SfxValue");

        musicSlider = FindSlider("Slider_Music");
        sfxSlider = FindSlider("Slider_Sfx");
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxChanged);

        HookButton("Btn_Close", Close);
    }

    void OnEnable()
    {
        Refresh();
    }

    // 数值文本是 Slider_Music / Slider_Sfx 的子物体，不在面板的直接子级上，所以要递归查找
    Text FindText(string childName)
    {
        foreach (Text t in GetComponentsInChildren<Text>(true))
            if (t.name == childName) return t;
        return null;
    }

    Slider FindSlider(string childName)
    {
        foreach (Slider s in GetComponentsInChildren<Slider>(true))
            if (s.name == childName) return s;
        return null;
    }

    /// <summary>给按钮挂监听：先播 UI 点击音，再执行业务逻辑</summary>
    void HookButton(string childName, UnityAction action)
    {
        Transform t = transform.Find(childName);
        if (t == null)
        {
            Debug.LogError($"[SettingsPanelUI] 未找到子控件 {childName}");
            return;
        }
        Button btn = t.GetComponent<Button>();
        if (btn == null) return;
        btn.onClick.AddListener(() =>
        {
            AudioManager.PlaySfx("ui_click");
            action();
        });
    }

    void OnMusicChanged(float value)
    {
        if (AudioManager.Instance == null) return;
        AudioManager.Instance.SetMusicVolume(value);
        RefreshValues();
    }

    void OnSfxChanged(float value)
    {
        if (AudioManager.Instance == null) return;
        AudioManager.Instance.SetSfxVolume(value);
        RefreshValues();
    }

    void Close()
    {
        gameObject.SetActive(false);
    }

    /// <summary>打开面板时把滑条同步到当前音量</summary>
    void Refresh()
    {
        if (AudioManager.Instance == null) return;
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(AudioManager.Instance.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(AudioManager.Instance.SfxVolume);
        RefreshValues();
    }

    void RefreshValues()
    {
        if (AudioManager.Instance == null) return;
        if (musicValueText != null)
            musicValueText.text = Mathf.RoundToInt(AudioManager.Instance.MusicVolume * 100f) + "%";
        if (sfxValueText != null)
            sfxValueText.text = Mathf.RoundToInt(AudioManager.Instance.SfxVolume * 100f) + "%";
    }
}
