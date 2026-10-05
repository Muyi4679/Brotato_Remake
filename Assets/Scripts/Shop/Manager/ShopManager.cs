using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ShopManager : MonoBehaviour
{
    public static ShopManager Instance;

    [Header("商店设置")]
    public List<Stats_Goods> allGoodsPool; // 所有商品池
    public int refreshCount = 4; //一次刷新几个
    public int refreshPrice = 10; //刷新价格

    [Header("引用")]
    public ShopSlot[] shopSlots; //商店槽位
    public GameObject shopPanel; //商店面板
    public Button RefreshButton;//刷新按钮
    public Button NextWaveButton;//进入下一波
    Text NextWaveText;

    // 状态
    private List<Stats_Goods> currentShopGoods = new List<Stats_Goods>();//当前都刷新了什么商品
    private bool[] isSold;//显示某个商品的是否被购买了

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

    private void OnEnable()
    {
        RefreshButton.onClick.AddListener(RefreshShop);
        NextWaveButton.onClick.AddListener(StartNextWave);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveEnded",OnWaveEnded);
    }

    private void OnDisable()
    {
        RefreshButton.onClick.RemoveListener(RefreshShop);
        NextWaveButton.onClick.RemoveListener(StartNextWave);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveEnded", OnWaveEnded);
    }

    private void Start()
    {
        RefreshShop();
        if (NextWaveButton != null)
        {
            NextWaveText=NextWaveButton.GetComponentInChildren<Text>();

        }
        else
        {
            Debug.LogError($"ShopManager:{NextWaveButton}为空,请检查！");
        }
    }

    void OnWaveEnded(Stats_Wave currentWaveData)
    {
        NextWaveText.text=$"出发(第{currentWaveData.waveNumber+2}波)";
    }

    public void RefreshShop()//刷新
    {
        currentShopGoods.Clear();
        isSold = new bool[refreshCount];

        //别忘写钱的相关逻辑

        // 随机获取商品
        for (int i = 0; i < refreshCount; i++)
        {
            if (allGoodsPool.Count == 0) break;

            var randomGoods = allGoodsPool[Random.Range(0, allGoodsPool.Count)];//随机取
            currentShopGoods.Add(randomGoods);
        }

        // 显示到UI
        UpdateShopUI();
    }

    public void BuyGoods(int index)//购买
    {
        if (isSold[index]) return;

        var goods = currentShopGoods[index];
        //if (GameManager.Instance.gold < goods.goodsPrice)
        //{
        //    Debug.Log("钱也不够");
        //    return;
        //}

        // 扣钱
        //GameManager.Instance.AddGold(-goods.goodsPrice);

        // 执行效果
        ApplyGoods(goods);

        // 标记已购买
        isSold[index] = true;
        UpdateShopUI();
    }

    void UpdateShopUI()//刷新商店UI
    {
        for (int i = 0; i < shopSlots.Length; i++)
        {
            bool shouldShow = i < currentShopGoods.Count && !isSold[i];
            shopSlots[i].gameObject.SetActive(shouldShow);

            if (shouldShow)
            {
                shopSlots[i].SetGoods(currentShopGoods[i], i, isSold[i]);
            }
        }
    }

    void ApplyGoods(Stats_Goods goods)
    {
        switch (goods.goodItemClass)
        {
            case ItemClass.Weapon:

                for (int i = 0; i < WeaponManager.Instance.weaponPositions.Length; i++)
                {
                    if (WeaponManager.Instance.GetWeaponInSlot(i) == null)
                    {
                        WeaponManager.Instance.AddWeapon(i, goods.goodsGameObject, goods);
                        break;
                    }
                }
                break;

            case ItemClass.Item://道具暂缺
                // 使用道具
                Debug.Log("使用道具：" + goods.goodsName);
                break;
        }
    }


    void StartNextWave()
    {
        EventCenter.GetInstance().EventTrigger("StartNextWave");

    }

    public void OpenShop() => shopPanel.SetActive(true);
    public void CloseShop() => shopPanel.SetActive(false);
}
