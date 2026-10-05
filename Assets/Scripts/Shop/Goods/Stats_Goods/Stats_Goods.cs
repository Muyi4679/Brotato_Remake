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

    public abstract List<string> GetStatsList();

}

public enum ItemClass
{
    Weapon, Item, Structure, Pet
}
