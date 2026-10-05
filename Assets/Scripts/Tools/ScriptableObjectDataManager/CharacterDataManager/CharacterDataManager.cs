using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.U2D.Animation;
using UnityEngine;
using UnityEngine.Rendering;

public class CharacterDataManager : MonoBehaviour
{
    public static CharacterDataManager Instance;

    #region Path
    public const string CharacterAllStatsPath = "ScriptableObject/Character";
    #endregion

    // 存储所有加载的角色数据
    private List<Stats_Character> allCharacterData = new List<Stats_Character>();
    // 检索用Dictionary：Key=角色ID，Value=所有Stats_Character数据文件
    private Dictionary<string,Stats_Character>characterDataDic=new Dictionary<string, Stats_Character>();
    
    void Awake()
    {
        // 单例初始化
        if (Instance == null)
        {
            Instance = this;
            LoadAllCharacterDatas();//启动时加载所有数据
            
        }
        
    }

    /// <summary>
    /// 从Resources加载所有角色数据
    /// </summary>
    private void LoadAllCharacterDatas() 
    {
        allCharacterData.Clear();
        characterDataDic.Clear();
        Stats_Character[] loadedCharacterData = Resources.LoadAll<Stats_Character>(CharacterAllStatsPath);
        if (loadedCharacterData == null || loadedCharacterData.Length == 0)
        {
            Debug.LogWarning($"{CharacterAllStatsPath}目录下未找到任何角色数据文件！");
        }

        foreach (Stats_Character data in loadedCharacterData)
        {
            // 容错：跳过ID为空的无效文件
            if (string.IsNullOrEmpty(data.StatID))
            {
                Debug.LogWarning($"角色数据文件 {data.name} 的characterID为空，已跳过！");
                continue;
            }

            // 存在该角色ID → 追加数据；不存在 → 新建列表
            if (characterDataDic.ContainsKey(data.StatID))
            {
                Debug.LogError($"发现重复的StatID:{data.StatID}(冲突文件:{data.name})");
            }
            else
            {
                //确认id没有重复后将加载出来的数据存入
                characterDataDic.Add(data.StatID, data);
                allCharacterData.Add(data);
            }
        }
    }
    /// <summary>
    /// 重新加载角色数据（编辑器模式下修改ScriptableObject后刷新）
    /// </summary>
    public void ReloadCharacterDatas()
    {
        LoadAllCharacterDatas();
        Debug.Log("已重新加载角色数据");
    }



    #region 对外检索接口
    /// <summary>
    /// 获取角色的数据（返回副本，避免外部修改）
    /// </summary>
    public List<Stats_Character> GetAllCharacterDatas()
    {
        return new List<Stats_Character>(allCharacterData);
    }
    /// <summary>
    /// 输入StatID得到相应的ScriptableObject文件
    /// </summary>
    /// <param name="StatID"></param>
    /// <returns></returns>

    public Stats_Character GetCharacterDataByID(string StatID)
    {
        if (characterDataDic.TryGetValue(StatID, out Stats_Character data))
        {
            return data;
        }
        Debug.LogWarning($"未找到ID为 {StatID} 的角色数据！");
        return null;
    }

    /// <summary>
    /// 检索字典中有无这个StatID
    /// </summary>
    /// <param name="StatID"></param>
    /// <returns></returns>
    public bool IsCharacterIDExist(string StatID)
    {
        return characterDataDic.ContainsKey(StatID);
    }
    
    #endregion

}
