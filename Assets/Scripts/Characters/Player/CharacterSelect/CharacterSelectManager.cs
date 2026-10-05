using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 角色选择管理器：负责在游戏开始前记录玩家选中的角色，
/// 并在 Player 初始化时提供选中的角色数据。
/// 若场景中未手动添加此脚本，会在首次使用时自动创建。
/// </summary>
public class CharacterSelectManager : MonoBehaviour
{
    public static CharacterSelectManager Instance;

    [Tooltip("默认选中的角色 StatID，当玩家未选择时使用")]
    public string defaultCharacterID = "WellRounded";

    // 当前选中的角色 StatID（运行时）
    private string selectedCharacterID;

    /// <summary>
    /// 获取实例，若不存在则自动创建
    /// </summary>
    public static CharacterSelectManager GetOrCreateInstance()
    {
        if (Instance == null)
        {
            GameObject obj = new GameObject("CharacterSelectManager");
            Instance = obj.AddComponent<CharacterSelectManager>();
        }
        return Instance;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // 初始化为默认角色
        selectedCharacterID = defaultCharacterID;
    }

    /// <summary>
    /// 设置选中的角色 StatID
    /// </summary>
    public void SetSelectedCharacter(string statID)
    {
        if (string.IsNullOrEmpty(statID))
        {
            Debug.LogWarning("CharacterSelectManager: 角色 StatID 不能为空");
            return;
        }
        selectedCharacterID = statID;
        Debug.Log($"CharacterSelectManager: 已选择角色 {statID}");
    }

    /// <summary>
    /// 获取当前选中的角色 StatID
    /// </summary>
    public string GetSelectedCharacterID()
    {
        if (string.IsNullOrEmpty(selectedCharacterID))
            selectedCharacterID = defaultCharacterID;
        return selectedCharacterID;
    }

    /// <summary>
    /// 获取所有可选的玩家角色数据列表
    /// </summary>
    public List<Stats_Player> GetAllPlayerCharacters()
    {
        List<Stats_Player> result = new List<Stats_Player>();
        if (CharacterDataManager.Instance == null)
        {
            Debug.LogError("CharacterSelectManager: CharacterDataManager 未初始化");
            return result;
        }

        var allData = CharacterDataManager.Instance.GetAllCharacterDatas();
        foreach (var data in allData)
        {
            if (data is Stats_Player playerData)
            {
                result.Add(playerData);
            }
        }
        return result;
    }

    /// <summary>
    /// 根据 StatID 获取玩家角色数据
    /// </summary>
    public Stats_Player GetPlayerCharacterByID(string statID)
    {
        if (CharacterDataManager.Instance == null) return null;
        return CharacterDataManager.Instance.GetCharacterDataByID(statID) as Stats_Player;
    }
}
