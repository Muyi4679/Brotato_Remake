using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 武器选择管理器：负责在游戏开始前管理可选的初始武器池，
/// 记录玩家选中的武器，并在确认后将其装备到 WeaponManager 的空槽位上。
/// 武器池自动从 Resources/ScriptableObject/Goods 中加载所有 ItemClass.Weapon 类型的商品，
/// 以后新增武器只需在该目录下添加对应的 Stats_Goods 资产（goodItemClass 设为 Weapon）即可。
/// 若场景中未手动添加此脚本，会在首次使用时自动创建。
/// </summary>
public class WeaponSelectManager : MonoBehaviour
{
    public static WeaponSelectManager Instance;

    [Tooltip("开局最多可选择几把武器")]
    public int maxSelectCount = 1;

    [Header("武器池路径")]
    [Tooltip("Resources 下武器商品（Stats_Goods）所在目录")]
    public string weaponGoodsPath = "ScriptableObject/Goods";

    // 可选武器池（运行时从 Resources 加载）
    private List<Stats_Goods> weaponPool = new List<Stats_Goods>();
    // 当前选中的武器
    private List<Stats_Goods> selectedWeapons = new List<Stats_Goods>();

    /// <summary>
    /// 获取实例，若不存在则自动创建
    /// </summary>
    public static WeaponSelectManager GetOrCreateInstance()
    {
        if (Instance == null)
        {
            GameObject obj = new GameObject("WeaponSelectManager");
            Instance = obj.AddComponent<WeaponSelectManager>();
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

        LoadWeaponPool();
    }

    /// <summary>
    /// 从 Resources 加载所有类型为 Weapon 的商品数据
    /// </summary>
    public void LoadWeaponPool()
    {
        weaponPool.Clear();
        Stats_Goods[] allGoods = Resources.LoadAll<Stats_Goods>(weaponGoodsPath);
        foreach (var goods in allGoods)
        {
            if (goods != null && goods.goodItemClass == ItemClass.Weapon)
            {
                weaponPool.Add(goods);
            }
        }

        if (weaponPool.Count == 0)
        {
            Debug.LogWarning($"WeaponSelectManager: 在 Resources/{weaponGoodsPath} 下未找到任何武器类商品数据");
        }
    }

    /// <summary>
    /// 获取所有可选武器（返回副本，防止外部修改）
    /// </summary>
    public List<Stats_Goods> GetAvailableWeapons()
    {
        if (weaponPool.Count == 0)
        {
            LoadWeaponPool();
        }
        return new List<Stats_Goods>(weaponPool);
    }

    /// <summary>
    /// 切换某把武器的选中状态
    /// </summary>
    /// <returns>操作是否成功</returns>
    public bool ToggleSelect(Stats_Goods goods)
    {
        if (goods == null) return false;

        if (selectedWeapons.Contains(goods))
        {
            selectedWeapons.Remove(goods);
            return true;
        }

        if (selectedWeapons.Count >= maxSelectCount)
        {
            Debug.Log($"WeaponSelectManager: 最多只能选择 {maxSelectCount} 把武器");
            return false;
        }

        selectedWeapons.Add(goods);
        return true;
    }

    /// <summary>
    /// 某把武器是否已被选中
    /// </summary>
    public bool IsSelected(Stats_Goods goods)
    {
        return goods != null && selectedWeapons.Contains(goods);
    }

    /// <summary>
    /// 获取当前选中的武器列表
    /// </summary>
    public List<Stats_Goods> GetSelectedWeapons()
    {
        return new List<Stats_Goods>(selectedWeapons);
    }

    /// <summary>
    /// 清空选择
    /// </summary>
    public void ClearSelection()
    {
        selectedWeapons.Clear();
    }

    /// <summary>
    /// 确认选择：把选中的武器依次装备到 WeaponManager 的空槽位上
    /// </summary>
    public void ApplySelectedWeapons()
    {
        if (WeaponManager.Instance == null)
        {
            Debug.LogError("WeaponSelectManager: WeaponManager 未初始化，无法装备武器");
            return;
        }

        // 先清空已有武器，保证开局武器完全由本次选择决定（支持重开游戏后重新选择）
        WeaponManager.Instance.ClearAllWeapons();

        foreach (var goods in selectedWeapons)
        {
            if (goods.goodsGameObject == null)
            {
                Debug.LogWarning($"WeaponSelectManager: 武器 {goods.goodsName} 未配置武器预制体（goodsGameObject）");
                continue;
            }

            // 找到第一个空槽位装备（传入 goods 供武器栏 UI 显示图标）
            bool equipped = false;
            for (int i = 0; i < WeaponManager.Instance.weaponPositions.Length; i++)
            {
                if (WeaponManager.Instance.GetWeaponInSlot(i) == null)
                {
                    WeaponManager.Instance.AddWeapon(i, goods.goodsGameObject, goods);
                    equipped = true;
                    break;
                }
            }
            if (!equipped)
            {
                Debug.LogWarning($"WeaponSelectManager: 武器槽位已满，{goods.goodsName} 未装备");
            }
        }
    }
}
