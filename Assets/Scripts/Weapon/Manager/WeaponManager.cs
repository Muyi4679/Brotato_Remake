using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponManager : MonoBehaviour
{
    [SerializeField] GameObject[] weaponList = new GameObject[6];
    Stats_Goods[] weaponGoods = new Stats_Goods[6];//各槽位武器对应的商品数据（用于武器栏 UI 显示图标）
    public Transform[] weaponPositions = new Transform[6];//武器槽位
    public static WeaponManager Instance;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;

        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    #region Enable
    private void OnEnable()
    {
        
    }

    private void OnDisable()
    {
        
    }
    #endregion

    public void AddWeapon(int slotIndex, GameObject weapon)
    {
        AddWeapon(slotIndex, weapon, null);
    }

    /// <summary>
    /// 装备武器到指定槽位（goods 为该武器对应的商品数据，用于武器栏 UI 显示图标）
    /// </summary>
    public void AddWeapon(int slotIndex, GameObject weapon, Stats_Goods goods)
    {
        if (weaponList.Length < 0 || weaponList.Length > 6)
        {
            Debug.LogWarning("槽位数量范围不正确！");
            return;
        }
        if (weapon == null)
        {
            Debug.LogWarning($"WeaponManager:{weapon}为空，检查！");
            return;
        }
        RemoveWeapon(slotIndex);
        CreateManager.GetInstance().Create(weapon.name, weapon, weaponPositions[slotIndex].position, (obj) =>
        {
            obj.transform.parent = weaponPositions[slotIndex];
        });
        weaponList[slotIndex] = weapon;
        weaponGoods[slotIndex] = goods;
        EventCenter.GetInstance().EventTrigger("OnWeaponChanged");
    }

    public void RemoveWeapon(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return;

        if (weaponList[slotIndex] != null)
        {
            PoolManager.GetInstance().PushObj(weaponList[slotIndex].name, weaponList[slotIndex].gameObject);
            weaponList[slotIndex] = null;
            weaponGoods[slotIndex] = null;
            EventCenter.GetInstance().EventTrigger("OnWeaponChanged");
        }
    }

    public void ClearAllWeapons()
    {
        for (int i = 0; i < 6; i++)
        {
            RemoveWeapon(i);
        }
    }

    public GameObject GetWeaponInSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return null;
        if(weaponList[slotIndex]!=null)
            return weaponList[slotIndex];
        else
            return null;
    }

    /// <summary>
    /// 获取槽位武器对应的商品数据（含图标等，供武器栏 UI 使用）
    /// </summary>
    public Stats_Goods GetWeaponGoodsInSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return null;
        return weaponGoods[slotIndex];
    }
}
