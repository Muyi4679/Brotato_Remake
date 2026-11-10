using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店左下角道具栏：展示当前土豆角色与已获得的道具图标。
/// 格子（Slot）预先摆在场景 Hierarchy 里，这里只负责填图标和显隐。
/// 第 0 格固定显示当前土豆角色，后面的格子留给道具。
/// </summary>
public class ShopItemBarUI : MonoBehaviour
{
    [Header("格子图标（从左到右；第 0 格为当前土豆角色）")]
    public Image[] slotIcons;

    [Header("点击格子查看详情（每格自带的弹窗挂在格子下面）")]
    public Button[] slotButtons;
    public ItemInfoPopup[] slotPopups;

    [Tooltip("是否允许点击格子查看详情；暂停面板里的道具栏只展示，应关闭")]
    public bool allowClick = true;

    private Player player;

    // 格子背景图（选中时染白）与它们的原始底色，运行时从格子根节点自动取
    private Image[] slotFrames;
    private Color[] slotBaseColors;

    // 各格子当前对应的商品（第 0 格是角色，走角色详情分支，这里留 null 占位）
    private readonly List<Stats_Goods> slotGoods = new List<Stats_Goods>();

    private void Awake()
    {
        CacheSlotFrames();

        if (slotButtons == null) return;
        for (int i = 0; i < slotButtons.Length; i++)
        {
            if (slotButtons[i] == null) continue;
            if (!allowClick)
            {
                //只展示不可点击：禁用 Button 组件，既不响应点击也不触发悬停态，图标视觉不受影响
                slotButtons[i].enabled = false;
                continue;
            }
            int index = i;//闭包捕获下标，点击时按格子查对应商品
            slotButtons[i].onClick.AddListener(() => OnSlotClicked(index));
        }
    }

    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener(Player.CharacterSwappedEvent, Refresh);
        EventCenter.GetInstance().AddEventListener(Player.ItemChangedEvent, Refresh);
        Refresh();
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener(Player.CharacterSwappedEvent, Refresh);
        EventCenter.GetInstance().RemoveEventListener(Player.ItemChangedEvent, Refresh);
        HideAllPopups();//面板关闭时收起详情
        UpdateSlotFrames();
    }

    /// <summary>
    /// 重新填充道具栏：第 0 格为当前土豆角色，后面依次是已获得的道具
    /// </summary>
    public void Refresh()
    {
        HideAllPopups();//商品变化时收起旧详情
        slotGoods.Clear();
        int used = 0;

        // 第 0 格：当前土豆角色（不展示详情，占位 null）
        Stats_Player current = GetCurrentCharacter();
        if (current != null)
        {
            Sprite icon = LoadCharacterIcon(current);
            if (SetSlot(used, icon))
            {
                slotGoods.Add(null);
                used++;
            }
        }

        // 之后依次填道具图标
        Player owner = GetPlayer();
        if (owner != null && owner.OwnedItems != null)
        {
            foreach (Stats_ItemGoods item in owner.OwnedItems)
            {
                if (!SetSlot(used, item != null ? item.goodsIconImage : null)) break;
                slotGoods.Add(item);
                used++;
            }
        }

        // 隐藏没有内容的格子
        for (int i = used; i < slotIcons.Length; i++)
        {
            slotGoods.Add(null);
            if (slotIcons[i] == null) continue;
            slotIcons[i].transform.parent.gameObject.SetActive(false);
        }

        UpdateSlotFrames();
    }

    void OnSlotClicked(int index)
    {
        if (slotPopups == null || index < 0 || index >= slotPopups.Length || slotPopups[index] == null) return;

        // 再点同一个格子（详情还开着） = 关闭
        bool sameSlotOpen = slotPopups[index].gameObject.activeSelf;
        HideAllPopups();
        if (!sameSlotOpen) ShowPopup(index);
        UpdateSlotFrames();//选中格子的背景染白，其余恢复原色
    }

    void ShowPopup(int index)
    {
        // 第 0 格是当前土豆角色：数值取角色资产本体，描述取对应角色商品
        if (index == 0)
        {
            Stats_Player current = GetCurrentCharacter();
            if (current == null) return;

            Stats_Player baseStats = current;
            if (CharacterDataManager.Instance != null)
            {
                Stats_Character data = CharacterDataManager.Instance.GetCharacterDataByID(current.StatID);
                Stats_Player asPlayer = data as Stats_Player;
                if (asPlayer != null) baseStats = asPlayer;
            }
            slotPopups[0].ShowCharacter(baseStats, LoadCharacterIcon(baseStats), FindCharacterDescription(baseStats.StatID));
            return;
        }

        if (index >= slotGoods.Count || slotGoods[index] == null) return;
        slotPopups[index].Show(slotGoods[index]);
    }

    /// <summary>
    /// 缓存各格子的背景图与原始底色：格子根节点上的 Image 就是背景，图标是它的子物体
    /// </summary>
    void CacheSlotFrames()
    {
        if (slotIcons == null) return;
        slotFrames = new Image[slotIcons.Length];
        slotBaseColors = new Color[slotIcons.Length];
        for (int i = 0; i < slotIcons.Length; i++)
        {
            if (slotIcons[i] == null) continue;
            Transform slotRoot = slotIcons[i].transform.parent;
            if (slotRoot == null) continue;
            Image frame = slotRoot.GetComponent<Image>();
            if (frame == null) continue;
            slotFrames[i] = frame;
            slotBaseColors[i] = frame.color;
        }
    }

    /// <summary>
    /// 详情弹窗开着的那个格子背景染白（和武器栏选中效果一致），其余恢复原始底色
    /// </summary>
    void UpdateSlotFrames()
    {
        if (slotFrames == null) return;
        for (int i = 0; i < slotFrames.Length; i++)
        {
            if (slotFrames[i] == null) continue;
            bool selected = slotPopups != null && i < slotPopups.Length
                && slotPopups[i] != null && slotPopups[i].gameObject.activeSelf;
            //选中染白，保留背景原本的透明度（和武器栏选中效果一致）
            slotFrames[i].color = selected
                ? new Color(1f, 1f, 1f, slotBaseColors[i].a)
                : slotBaseColors[i];
        }
    }

    // 角色商品描述缓存（角色数值在 Stats_Player，描述在对应的 Stats_CharacterGoods）
    static Stats_CharacterGoods[] characterGoodsCache;

    static string FindCharacterDescription(string statID)
    {
        if (string.IsNullOrEmpty(statID)) return null;
        if (characterGoodsCache == null)
            characterGoodsCache = Resources.LoadAll<Stats_CharacterGoods>("ScriptableObject/Goods");
        foreach (Stats_CharacterGoods goods in characterGoodsCache)
        {
            if (goods != null && goods.characterStatID == statID) return goods.description;
        }
        return null;
    }

    void HideAllPopups()
    {
        if (slotPopups == null) return;
        foreach (ItemInfoPopup popup in slotPopups)
        {
            if (popup != null) popup.Hide();
        }
    }

    bool SetSlot(int index, Sprite sprite)
    {
        if (index < 0 || index >= slotIcons.Length || slotIcons[index] == null) return false;
        if (sprite == null) return false;

        GameObject slotRoot = slotIcons[index].transform.parent.gameObject;
        slotRoot.SetActive(true);

        slotIcons[index].sprite = sprite;
        slotIcons[index].enabled = true;
        return true;
    }

    Player GetPlayer()
    {
        if (player == null) player = FindObjectOfType<Player>();
        return player;
    }

    Stats_Player GetCurrentCharacter()
    {
        Player owner = GetPlayer();
        if (owner != null && owner.playerStats != null) return owner.playerStats;

        // 场景里还没有 Player 时，退回选人界面记录的角色
        var selectManager = CharacterSelectManager.GetOrCreateInstance();
        return selectManager.GetPlayerCharacterByID(selectManager.GetSelectedCharacterID());
    }

    Sprite LoadCharacterIcon(Stats_Player stats)
    {
        string path = stats.iconPath;
        if (string.IsNullOrEmpty(path))
        {
            string id = stats.StatID.ToLower();
            path = $"ArtRes/Characters/Player/Characters/{id}/{id}_icon";
        }

        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null) Debug.LogWarning($"ShopItemBarUI: 找不到角色图标 {path}");
        return sprite;
    }
}
