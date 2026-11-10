using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;


public abstract class Stats_Goods : ScriptableObject
{
    public string goodsName;//物品名
    public int goodsPrice;//物品价格
    public ItemClass goodItemClass;//物品属于哪一类
    public Sprite goodsIconImage;//物品在商店的图像
    public GameObject goodsGameObject;//与商品相关的道具
    [TextArea] public string description; // 物品描述

    /// <summary>
    /// 取该商品在指定档位下要展示的属性行（0=I 级，1=II 级，2=III 级，3=IV 级）。
    /// 商店按档位上架时传入实际档位，武器读对应档位数值，道具按档位放大加成。
    /// </summary>
    public abstract List<string> GetStatsList(int tier);

    // 默认展示 I 级数值（道具栏详情等只关心基础值的场景）
    public List<string> GetStatsList()
    {
        return GetStatsList(0);
    }

}

public enum ItemClass
{
    Weapon, Item, Structure, Pet,
    Character//商店出售的土豆角色（购买后替换当前角色）
}
