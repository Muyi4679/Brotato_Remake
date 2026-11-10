using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponManager : MonoBaseManager<WeaponManager>
{
    [SerializeField] GameObject[] weaponList = new GameObject[6];//各槽位武器的预制体（实例挂在 weaponPositions 子物体下）
    Stats_Goods[] weaponGoods = new Stats_Goods[6];//各槽位武器对应的商品数据（用于武器栏 UI 显示图标）
    int[] weaponTiers = new int[6];//各槽位武器的档位（0~3，对应 I~IV 级）
    public Transform[] weaponPositions = new Transform[6];//武器槽位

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
        AddWeapon(slotIndex, weapon, goods, 0);
    }

    /// <summary>
    /// 以指定档位装备武器到指定槽位（合成升档时用）
    /// </summary>
    public void AddWeapon(int slotIndex, GameObject weapon, Stats_Goods goods, int tier)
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
        int t = Mathf.Clamp(tier, 0, WeaponBase.MaxTier);
        CreateManager.GetInstance().Create(weapon.name, weapon, weaponPositions[slotIndex].position, (obj) =>
        {
            obj.transform.parent = weaponPositions[slotIndex];
            // 从对象池取出的实例可能带着旧档位数值，必须按目标档位重新应用
            WeaponBase wb = obj.GetComponent<WeaponBase>();
            if (wb != null) wb.SetTier(t);
        });
        weaponList[slotIndex] = weapon;
        weaponGoods[slotIndex] = goods;
        weaponTiers[slotIndex] = t;
        EventCenter.GetInstance().EventTrigger("OnWeaponChanged");
    }

    public void RemoveWeapon(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return;

        if (weaponList[slotIndex] != null)
        {
            // weaponList 存的是预制体引用，真正的实例挂在 weaponPositions 子物体下；
            // 必须把实例回池，把预制体推进池子会污染对象池
            WeaponBase instance = GetWeaponInstance(slotIndex);
            if (instance != null)
            {
                PoolManager.GetInstance().PushObj(weaponList[slotIndex].name, instance.gameObject);
            }
            weaponList[slotIndex] = null;
            weaponGoods[slotIndex] = null;
            weaponTiers[slotIndex] = 0;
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

    /// <summary>
    /// 把已有武器按原顺序向前补齐，填满最前面的空槽（卖出/合成后调用）
    /// </summary>
    void CompactWeapons()
    {
        int target = 0;
        bool moved = false;

        for (int src = 0; src < 6; src++)
        {
            if (weaponList[src] == null) continue;

            if (src != target)
            {
                MoveWeaponToSlot(src, target);
                moved = true;
            }
            target++;
        }

        if (moved)
        {
            EventCenter.GetInstance().EventTrigger("OnWeaponChanged");
        }
    }

    /// <summary>
    /// 把 from 槽位的武器（数据 + 实际实例）移动到 to 空槽位
    /// </summary>
    void MoveWeaponToSlot(int from, int to)
    {
        WeaponBase instance = GetWeaponInstance(from);
        if (instance != null && weaponPositions[to] != null)
        {
            // 实例原本就贴在槽位原点，换父物体后把本地坐标归零即可落到新槽位
            instance.transform.SetParent(weaponPositions[to], false);
            instance.transform.localPosition = Vector3.zero;
        }

        weaponList[to] = weaponList[from];
        weaponGoods[to] = weaponGoods[from];
        weaponTiers[to] = weaponTiers[from];

        weaponList[from] = null;
        weaponGoods[from] = null;
        weaponTiers[from] = 0;
    }

    /// <summary>
    /// 最前面的空槽下标，没有空槽返回 -1
    /// </summary>
    int GetFirstEmptySlot()
    {
        for (int i = 0; i < 6; i++)
        {
            if (weaponList[i] == null) return i;
        }
        return -1;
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

    /// <summary>
    /// 获取槽位上的武器实例（挂在 weaponPositions 下的实际物体），无武器返回 null
    /// </summary>
    public WeaponBase GetWeaponInstance(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return null;
        if (weaponList[slotIndex] == null || weaponPositions[slotIndex] == null) return null;
        return weaponPositions[slotIndex].GetComponentInChildren<WeaponBase>();
    }

    /// <summary>
    /// 槽位武器的档位（0~3），无武器返回 -1
    /// </summary>
    public int GetWeaponTier(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return -1;
        return weaponList[slotIndex] != null ? weaponTiers[slotIndex] : -1;
    }

    #region 合成 / 回收
    /// <summary>
    /// 查找可与指定槽合成的搭档槽：同款武器（同一预制体）、同档位、未满级。找不到返回 -1
    /// </summary>
    public int FindCombinePartner(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return -1;
        GameObject weapon = weaponList[slotIndex];
        if (weapon == null || weaponTiers[slotIndex] >= WeaponBase.MaxTier) return -1;

        for (int i = 0; i < 6; i++)
        {
            if (i == slotIndex) continue;
            if (weaponList[i] == weapon && weaponTiers[i] == weaponTiers[slotIndex])
                return i;
        }
        return -1;
    }

    public bool CanCombine(int slotIndex)
    {
        return FindCombinePartner(slotIndex) >= 0;
    }

    /// <summary>
    /// 合成：把指定槽武器与另一把同款同档武器合成为高一档（搭档槽被移除）。合成免费。
    /// 剩余武器会先向前补齐，升级后的武器放入最前面的空位，新槽位下标通过 newSlotIndex 返回。
    /// </summary>
    public bool TryCombine(int slotIndex, out int newSlotIndex)
    {
        newSlotIndex = -1;
        int partner = FindCombinePartner(slotIndex);
        if (partner < 0) return false;

        GameObject prefab = weaponList[slotIndex];
        Stats_Goods goods = weaponGoods[slotIndex];
        int newTier = weaponTiers[slotIndex] + 1;

        RemoveWeapon(partner);
        RemoveWeapon(slotIndex);

        // 合成会空出两个槽位：先把剩余武器补到最前面，再把升级后的武器放进第一个空位
        CompactWeapons();
        newSlotIndex = GetFirstEmptySlot();
        if (newSlotIndex < 0) return false;

        AddWeapon(newSlotIndex, prefab, goods, newTier);

        // 合成后立即存档：商店阶段退出游戏再继续，合成结果不会丢
        SaveManager saveManager = SaveManager.GetOrCreateInstance();
        if (saveManager != null) saveManager.SaveGame();
        return true;
    }

    /// <summary>
    /// 查找满槽时可自动合成的已有武器槽：同款、同档位、未满级。找不到返回 -1
    /// </summary>
    int FindAutoCombineSlot(GameObject weaponPrefab, int boughtTier)
    {
        if (weaponPrefab == null) return -1;

        boughtTier = Mathf.Clamp(boughtTier, 0, WeaponBase.MaxTier);
        if (boughtTier >= WeaponBase.MaxTier) return -1;//已满级，无法再合成

        for (int i = 0; i < 6; i++)
        {
            if (weaponList[i] == weaponPrefab && weaponTiers[i] == boughtTier)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// 满槽时能否与已有武器直接合成（只判断不修改，供商店决定购买按钮是否生效）
    /// </summary>
    public bool CanAutoCombine(GameObject weaponPrefab, int boughtTier)
    {
        return FindAutoCombineSlot(weaponPrefab, boughtTier) >= 0;
    }

    /// <summary>
    /// 是否还有空的武器槽。没有空槽时，买新武器必须先能合成，否则购买无效
    /// </summary>
    public bool HasEmptyWeaponSlot()
    {
        for (int i = 0; i < 6; i++)
        {
            if (weaponList[i] == null) return true;
        }
        return false;
    }

    /// <summary>
    /// 满槽时自动合成：把新买到的武器与已持有的同款同档武器合成升一档。
    /// 遵循"两把同档才能合成"的规则——找到同档同款才合成，否则返回 false。
    /// </summary>
    public bool TryAutoCombine(GameObject weaponPrefab, int boughtTier)
    {
        int targetSlot = FindAutoCombineSlot(weaponPrefab, boughtTier);
        if (targetSlot < 0) return false;

        int newTier = Mathf.Clamp(boughtTier, 0, WeaponBase.MaxTier) + 1;
        Stats_Goods goods = weaponGoods[targetSlot];
        RemoveWeapon(targetSlot);
        AddWeapon(targetSlot, weaponPrefab, goods, newTier);
        return true;
    }

    /// <summary>
    /// 回收指定槽武器：返还当前档位价格 25% 的金钱并移除武器。返回返还金额（无武器返回 0）
    /// </summary>
    public int RecycleWeapon(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 6) return 0;
        if (weaponList[slotIndex] == null) return 0;

        WeaponBase instance = GetWeaponInstance(slotIndex);
        int refund = instance != null ? instance.RecycleRefund : 1;
        RemoveWeapon(slotIndex);
        CompactWeapons();//卖出后把后面的武器补到前面的空位

        if (MoneyManager.Instance != null)
        {
            MoneyManager.Instance.AddMoney(refund);
        }

        // 卖出后立即存档：商店阶段退出游戏再继续，武器与金钱不会回到卖出前
        SaveManager saveManager = SaveManager.GetOrCreateInstance();
        if (saveManager != null) saveManager.SaveGame();
        return refund;
    }
    #endregion
}
