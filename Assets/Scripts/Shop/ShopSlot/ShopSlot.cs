using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ShopSlot : MonoBehaviour//商店槽位脚本
{
    [Header("基础UI")]
    public Image icon;
    public Text nameText;
    public Text priceText;
    public Text goodTypeText;
    public Button buyBtn;
    public Text descriptionText;

    [Header("属性文本组（Grid里的每个Text）")]
    public Text[] statTexts;

    private Stats_Goods _goods;
    private int index;

    private void OnEnable()
    {
        buyBtn.onClick.AddListener(() => ShopManager.Instance.BuyGoods(index));
    }

    private void OnDisable()
    {
        buyBtn.onClick.RemoveListener(() => ShopManager.Instance.BuyGoods(index));
    }

    public void SetGoods(Stats_Goods goods, int index, bool isSold)
    {
        _goods = goods;
        this.index = index;

        icon.sprite = _goods.goodsIconImage;
        nameText.text = _goods.goodsName;
        priceText.text = _goods.goodsPrice.ToString();
        SetGoodsType(goods);
        if (!string.IsNullOrEmpty(_goods.description)) 
        {
            descriptionText.text = _goods.description;
        }
        //buyBtn.interactable = !isSold;
        
        // 动态显示属性
        UpdateStatsUI(goods.GetStatsList());
    }

    void SetGoodsType(Stats_Goods goods) 
    {
        switch (goods.goodItemClass) 
        {
            case ItemClass.Weapon:
                goodTypeText.text = "武器";
                break;
            case ItemClass.Item:
                goodTypeText.text = "道具";
                break;
            case ItemClass.Pet:
                goodTypeText.text = "宠物";
                break;
            case ItemClass.Structure:
                goodTypeText.text = "建筑物";
                break;
        }
            
    }

    // 动态设置每个属性+描述
    void UpdateStatsUI(List<string> stats)
    {
        foreach (var t in statTexts) t.gameObject.SetActive(false);

        for (int i = 0; i < stats.Count; i++)
        {
            if (i >= statTexts.Length) break;
            statTexts[i].text = stats[i];
            statTexts[i].gameObject.SetActive(true);
        }
    }



}
