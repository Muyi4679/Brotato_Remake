using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音频管理器（场景单例，挂 Managers 物体下）：
/// 1. BGM：固定一首战斗曲，循环播放，波次开始时淡入、游戏失败/通关/回主菜单时淡出；
/// 2. SFX：AudioSource 池轮播，同帧同 key 限播 3 次，音高 ±15% 抖动防重复感；
/// 3. 音量：音乐/音效分开，持久化到独立的 settings.json（与局内存档 run_save.json 分开），设置面板实时调；
/// 4. 业务侧只调静态 API：AudioManager.PlaySfx("shoot")，不持有本组件引用。
/// </summary>
public class AudioManager : MonoBaseManager<AudioManager>
{
    [Header("音频库（SFX key → clip 映射）")]
    public AudioLibrary library;

    [Header("战斗BGM（固定一首，循环）")]
    public AudioClip bgmClip;

    [Header("参数")]
    [Tooltip("BGM 淡入淡出时长（秒，实时，不受暂停影响）")]
    [Min(0f)] public float bgmFadeTime = 1f;

    [Tooltip("SFX AudioSource 池大小（轮播复用）")]
    [Range(2, 32)] public int sfxPoolSize = 12;

    [Tooltip("同帧同 key 最多播放次数")]
    [Range(1, 10)] public int maxSameKeyPerFrame = 3;

    /// <summary>音乐音量 0~1（设置面板读写）</summary>
    public float MusicVolume { get; private set; } = 1f;
    /// <summary>音效音量 0~1（设置面板读写）</summary>
    public float SfxVolume { get; private set; } = 1f;

    AudioSource bgmSource;
    AudioSource[] sfxPool;
    int sfxIndex;

    // 同帧限播统计
    readonly Dictionary<string, int> playCountThisFrame = new Dictionary<string, int>();
    int lastCountedFrame = -1;

    // BGM 淡入淡出：fadeFactor 0~1，实际音量 = MusicVolume × fadeFactor
    float bgmFadeFactor;
    Coroutine bgmFadeCoroutine;

    protected override void OnInit()
    {
        // 音量从独立的 settings.json 读取；没有存档时用默认值（音乐默认静音，调大后才有 BGM）
        SettingsSaveData savedSettings = SettingsStore.Load();
        MusicVolume = Mathf.Clamp01(savedSettings.musicVolume);
        SfxVolume = Mathf.Clamp01(savedSettings.sfxVolume);

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.loop = true;
        bgmSource.playOnAwake = false;
        bgmSource.spatialBlend = 0f;
        bgmSource.volume = 0f;

        sfxPool = new AudioSource[Mathf.Max(2, sfxPoolSize)];
        for (int i = 0; i < sfxPool.Length; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            sfxPool[i] = s;
        }
    }

    void OnEnable()
    {
        EventCenter ec = EventCenter.GetInstance();
        ec.AddEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        ec.AddEventListener("GameFailed", StopBgm);
        ec.AddEventListener("OnLevelCompleted", StopBgm);
        ec.AddEventListener("PauseBackToMenu", StopBgm);
    }

    void OnDisable()
    {
        EventCenter ec = EventCenter.GetInstance();
        ec.RemoveEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        ec.RemoveEventListener("GameFailed", StopBgm);
        ec.RemoveEventListener("OnLevelCompleted", StopBgm);
        ec.RemoveEventListener("PauseBackToMenu", StopBgm);

        // 退出/切场景时把还没落盘的音量立刻写入设置存档
        if (settingsSaveCountdown >= 0f)
        {
            settingsSaveCountdown = -1f;
            FlushSettings();
        }
    }

    #region BGM
    void OnWaveStarted(Stats_Wave waveData)
    {
        PlayBgm();
    }

    /// <summary>播放战斗 BGM（已在播同一首时不打断）</summary>
    public void PlayBgm()
    {
        if (bgmClip == null) return;
        if (bgmSource.clip == bgmClip && bgmSource.isPlaying) return;
        bgmSource.clip = bgmClip;
        bgmSource.Play();
        StartBgmFade(1f);

        // 临时诊断：确认 BGM 是否在非战斗阶段被拉起，确认后可删除
        Debug.Log($"[BGM] 开始播放 {bgmClip.name} 帧={Time.frameCount}", this);
    }

    /// <summary>淡出并停止 BGM</summary>
    public void StopBgm()
    {
        if (!bgmSource.isPlaying) return;
        StartBgmFade(0f);
    }

    void StartBgmFade(float targetFactor)
    {
        if (bgmFadeCoroutine != null) StopCoroutine(bgmFadeCoroutine);
        bgmFadeCoroutine = StartCoroutine(BgmFadeCoroutine(targetFactor));
    }

    IEnumerator BgmFadeCoroutine(float targetFactor)
    {
        float startFactor = bgmFadeFactor;
        float duration = Mathf.Max(0.01f, bgmFadeTime);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            bgmFadeFactor = Mathf.Lerp(startFactor, targetFactor, t / duration);
            ApplyBgmVolume();
            yield return null;
        }
        bgmFadeFactor = targetFactor;
        ApplyBgmVolume();
        if (targetFactor <= 0f) bgmSource.Stop();
        bgmFadeCoroutine = null;
    }

    void ApplyBgmVolume()
    {
        bgmSource.volume = MusicVolume * bgmFadeFactor;
    }
    #endregion

    #region 音量设置（设置面板调用）
    public void SetMusicVolume(float v)
    {
        MusicVolume = Mathf.Clamp01(v);
        ApplyBgmVolume();
        MarkSettingsDirty();
    }

    public void SetSfxVolume(float v)
    {
        SfxVolume = Mathf.Clamp01(v);
        MarkSettingsDirty();
    }

    float settingsSaveCountdown = -1f;//拖滑条时不要每帧写盘：停止变化 0.25 秒后再落盘

    void Update()
    {
        if (settingsSaveCountdown < 0f) return;

        settingsSaveCountdown -= Time.unscaledDeltaTime;
        if (settingsSaveCountdown > 0f) return;

        settingsSaveCountdown = -1f;
        FlushSettings();
    }

    void MarkSettingsDirty()
    {
        settingsSaveCountdown = 0.25f;
    }

    /// <summary>把当前音量写入独立的设置存档 settings.json（与局内存档 run_save.json 分开）</summary>
    void FlushSettings()
    {
        SettingsSaveData data = SettingsStore.Load();// 先读再写，保留文件里其它字段
        data.musicVolume = MusicVolume;
        data.sfxVolume = SfxVolume;
        SettingsStore.Save(data);
    }
    #endregion

    #region SFX
    /// <summary>
    /// 播一次音效（静态入口，业务侧唯一调用方式）。
    /// key 在 AudioLibrary 资产里配置；volumeScale 为本次播放的额外音量倍率。
    /// </summary>
    public static void PlaySfx(string key, float volumeScale = 1f, float pitchJitter = 0.15f)
    {
        if (Instance == null) return;
        Instance.PlaySfxInternal(key, volumeScale, pitchJitter);
    }

    void PlaySfxInternal(string key, float volumeScale, float pitchJitter)
    {
        if (library == null) return;

        // 同帧同 key 限播（如一波子弹同帧命中，避免音量叠加炸耳）
        if (Time.frameCount != lastCountedFrame)
        {
            lastCountedFrame = Time.frameCount;
            playCountThisFrame.Clear();
        }
        playCountThisFrame.TryGetValue(key, out int count);
        if (count >= maxSameKeyPerFrame) return;
        playCountThisFrame[key] = count + 1;

        AudioLibrary.Entry entry = library.Get(key);
        if (entry == null)
        {
            Debug.LogWarning($"AudioManager：音频库里没有 key \"{key}\"");
            return;
        }
        if (entry.clips == null || entry.clips.Length == 0) return;

        AudioClip clip = entry.clips[Random.Range(0, entry.clips.Length)];
        if (clip == null) return;

        AudioSource src = sfxPool[sfxIndex];
        sfxIndex = (sfxIndex + 1) % sfxPool.Length;
        src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        src.PlayOneShot(clip, entry.volume * volumeScale * SfxVolume);

        // 临时诊断：定位"进大厅一段时间后莫名响一声"的来源，确认后可删除
        Debug.Log($"[SFX] key={key} clip={clip.name} 音量={entry.volume * volumeScale * SfxVolume:F3} 帧={Time.frameCount}", this);
    }
    #endregion
}
