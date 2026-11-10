using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音频库 SO：key → 一组 clip（随机挑一个播）+ 音量缩放。
/// 在 Project 窗口右键 Create → ScriptableObject → AudioLibrary 创建资产，
/// 条目在 Inspector 里配置；运行时通过 AudioManager.PlaySfx("key") 使用。
/// </summary>
[CreateAssetMenu(fileName = "AudioLibrary", menuName = "ScriptableObject/AudioLibrary", order = 0)]
public class AudioLibrary : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        [Tooltip("调用时用的名字，如 shoot / player_hurt / pickup / ui_click")]
        public string key;
        [Tooltip("该 key 对应的音效，多个时每次随机挑一个")]
        public AudioClip[] clips;
        [Tooltip("音量缩放（叠在全局音效音量之上）")]
        [Range(0f, 1f)] public float volume = 1f;
    }

    public List<Entry> entries = new List<Entry>();

    Dictionary<string, Entry> cache;

    /// <summary>
    /// 按 key 查条目，找不到返回 null（首次访问时建字典缓存）
    /// </summary>
    public Entry Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (cache == null)
        {
            cache = new Dictionary<string, Entry>();
            foreach (Entry e in entries)
            {
                if (e == null || string.IsNullOrEmpty(e.key)) continue;
                if (cache.ContainsKey(e.key))
                {
                    Debug.LogWarning($"AudioLibrary：key 重复 {e.key}，后一条被忽略");
                    continue;
                }
                cache.Add(e.key, e);
            }
        }
        cache.TryGetValue(key, out Entry e2);
        return e2;
    }
}
