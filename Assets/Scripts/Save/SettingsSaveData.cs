using System.IO;
using UnityEngine;

/// <summary>
/// 设置存档内容：只存玩家偏好（音量等），与局内存档 RunSaveData 完全分开。
/// </summary>
[System.Serializable]
public class SettingsSaveData
{
    public float musicVolume = 0f;
    public float sfxVolume = 1f;
}

/// <summary>
/// 设置存档读写：独立文件 persistentDataPath/settings.json，不会覆盖也读取不到 run_save.json。
/// </summary>
public static class SettingsStore
{
    public const string FileName = "settings.json";

    public static string FilePath { get { return Path.Combine(Application.persistentDataPath, FileName); } }

    /// <summary>读取设置；文件不存在或损坏时返回默认值</summary>
    public static SettingsSaveData Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (!string.IsNullOrEmpty(json))
                {
                    SettingsSaveData data = JsonUtility.FromJson<SettingsSaveData>(json);
                    if (data != null) return data;
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"SettingsStore: 读取设置存档失败（{e.Message}），使用默认值");
        }

        return new SettingsSaveData();
    }

    /// <summary>写入设置（缩进格式，方便直接打开查看）</summary>
    public static void Save(SettingsSaveData data)
    {
        if (data == null) return;

        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"SettingsStore: 写入设置存档失败（{e.Message}）");
        }
    }
}
