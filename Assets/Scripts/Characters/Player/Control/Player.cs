using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cinemachine;

public class Player : MonoBehaviour
{

    Animator anim;
    Rigidbody2D rb;

    //[SerializeField] float moveSpeed = 8;
    float moveHorizontal, moveVertical;
    Vector2 movement;

    public int facingDir { get; private set; } = 1;
    public bool facingRight { get; private set; } = true;

    public Stats_Player playerStats { get; set; }//玩家属性实例
    //string playerStatsRoute;//选择模式路径

    // 商店换人后通知属性面板等 UI 刷新
    public const string CharacterSwappedEvent = "OnPlayerCharacterSwapped";

    // 获得道具后通知道具栏刷新
    public const string ItemChangedEvent = "OnPlayerItemChanged";

    // 商店买到的道具（按购买顺序，供左下角道具栏显示）
    readonly List<Stats_ItemGoods> ownedItems = new List<Stats_ItemGoods>();

    /// <summary>
    /// 已拥有的道具列表（按购买顺序）
    /// </summary>
    public List<Stats_ItemGoods> OwnedItems { get { return ownedItems; } }

    /// <summary>
    /// 已累计的升级加成（只读），供存档系统序列化；恢复进度请用 RestoreState
    /// </summary>
    public IReadOnlyDictionary<UpgradeStatType, float> AccumulatedUpgrades { get { return accumulatedUpgrades; } }

    // 本局已累计的升级加成（换角色时重新套用到新角色，避免换人丢失成长）
    readonly Dictionary<UpgradeStatType, float> accumulatedUpgrades = new Dictionary<UpgradeStatType, float>();

    [HideInInspector]public float currentHealth;//当前血量
    bool dead = false;
    bool canMove;

    #region 受击白光
    [Header("受击白光设置")]
    [Tooltip("受击一次时白光闪烁的次数")]
    [SerializeField] int hitFlashCount = 3;
    [Tooltip("每次变白持续的时间（秒）")]
    [SerializeField] float hitFlashOnTime = 0.06f;
    [Tooltip("每次变白之间恢复原色的间隔（秒）")]
    [SerializeField] float hitFlashOffTime = 0.06f;

    const string FlashShaderName = "Custom/SpriteFlash";//闪白着色器名称
    static readonly int FlashAmountPropertyID = Shader.PropertyToID("_FlashAmount");

    SpriteRenderer[] flashRenderers;//参与闪白的所有精灵渲染器（身体和双腿）
    Material flashMaterial;//运行时创建的闪白材质实例，所有渲染器共用
    Coroutine hitFlashCoroutine;//当前正在播放的闪白协程
    #endregion

    #region Flip&Move
    void Flip()
    {
        facingDir *= -1;
        facingRight = !facingRight;
        transform.Rotate(0, 180, 0);
    }

    public virtual void FlipController(float _x)
    {
        if (_x < 0 && facingRight)
        {
            Flip();
        }
        else if (_x > 0 && !facingRight)
        {
            Flip();
        }
    }

    public void SetVelocity(float _xVelocity, float _yVelocity)
    {
        rb.velocity = new Vector2(_xVelocity, _yVelocity);
        FlipController(_xVelocity);
    }

    void Move()
    {
        moveHorizontal = Input.GetAxisRaw("Horizontal");
        moveVertical = Input.GetAxisRaw("Vertical");

        movement = new Vector2(moveHorizontal, moveVertical).normalized;
        anim.SetFloat("velocity", movement.magnitude);//magnitude是向量的模长
    }
    #endregion

    private void OnEnable()
    {
        EventCenter.GetInstance().AddEventListener<bool>("SetPlayerMove",SetPlayerMove);
        EventCenter.GetInstance().AddEventListener("OnGameReset", ResetLocation);
        EventCenter.GetInstance().AddEventListener("OnStartGame", OnStartGame);
        EventCenter.GetInstance().AddEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);
        //EventCenter.GetInstance().AddEventListenerFunc("GetPlayerHealthInfo", () => { return new EventReturnData<PlayerHealthInfo>("Player",GetPlayerHealthInfo()); });
    }

    private void OnDisable()
    {
        EventCenter.GetInstance().RemoveEventListener<bool>("SetPlayerMove", SetPlayerMove);
        EventCenter.GetInstance().RemoveEventListener("OnGameReset", ResetLocation);
        EventCenter.GetInstance().RemoveEventListener("OnStartGame", OnStartGame);
        EventCenter.GetInstance().RemoveEventListener<Stats_Wave>("OnWaveStarted", OnWaveStarted);

    }

    void SetPlayerMove(bool canMove)
    {
        this.canMove = canMove;
    }

    void Start()
    {
        anim = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();

        // 场景加载时先用默认角色初始化（兜底）
        // 真正的角色会在 OnStartGame 时根据玩家选择重新加载
        string selectedID = CharacterSelectManager.GetOrCreateInstance().GetSelectedCharacterID();
        PlayerStatChoose(selectedID);

        // 初始化受击白光（需要在外观贴图替换之后，收集身体和双腿的渲染器）
        InitHitFlash();
    }

    /// <summary>
    /// 游戏开始时（玩家确认角色后）重新加载选中的角色数据并重置状态
    /// </summary>
    void OnStartGame()
    {
        // 重置死亡状态
        dead = false;

        // 根据角色选择管理器中玩家选中的角色重新加载
        string selectedID = CharacterSelectManager.GetOrCreateInstance().GetSelectedCharacterID();
        PlayerStatChoose(selectedID);

        // 重置位置
        ResetLocation();
    }

    void PlayerStatChoose(string playerModeName)
    {
        var playerMode = CharacterDataManager.Instance.GetCharacterDataByID(playerModeName) as Stats_Player;
        if (playerMode != null)
        {
            LoadCharacter(playerMode, true);
            Debug.Log($"Player: 已加载角色 {playerModeName}，最大血量 {playerStats.maxHealth}");
        }
        else
        {
            Debug.LogError($"转换失败：StatID为 {playerModeName} 的SO文件不是 Stats_Player 类型");
        }
    }

    /// <summary>
    /// 商店购买角色商品后换人：保留本局已获得的升级加成，新角色满血登场。
    /// 由 ShopManager 在角色商品生效时调用。
    /// </summary>
    public void SwapCharacter(Stats_Player newCharacter)
    {
        if (newCharacter == null) return;

        LoadCharacter(newCharacter, false);
        EventCenter.GetInstance().EventTrigger(CharacterSwappedEvent);
        Debug.Log($"Player: 商店换人 → {newCharacter.StatID}，最大血量 {playerStats.maxHealth}");
    }

    /// <summary>
    /// 加载角色数据：克隆 SO、套用已累计的升级加成并应用外观。
    /// clearUpgrades=true 用于开局/重开，false 用于商店换人（保留成长）。
    /// </summary>
    void LoadCharacter(Stats_Player playerMode, bool clearUpgrades)
    {
        if (clearUpgrades)
        {
            accumulatedUpgrades.Clear();
            ownedItems.Clear();
            EventCenter.GetInstance().EventTrigger(ItemChangedEvent);
        }

        // 克隆一份 SO 再使用：升级系统会在运行时修改属性，
        // 直接引用资产文件会把 .asset 数值改花（退出 Play 后残留），克隆体只存在于内存
        playerStats = Instantiate(playerMode);
        playerStats.StatID = playerMode.StatID;

        // 换人后把之前获得的升级加成重新套用到新角色
        foreach (var pair in accumulatedUpgrades)
        {
            AddStatValue(playerStats, pair.Key, pair.Value);
        }

        currentHealth = playerStats.maxHealth;// 换人满血，避免新角色以低血量登场
        ApplyAppearance(playerMode);
    }

    /// <summary>
    /// 应用一条升级词条加成（由 UpgradeManager 在玩家选卡时调用）。
    /// 只修改克隆出来的 playerStats，不会污染原始 SO 资产。
    /// </summary>
    public void ApplyUpgradeStat(UpgradeStatType type, float value)
    {
        if (playerStats == null || value == 0f) return;

        // 记录累计加成，商店换人时重新套用到新角色
        accumulatedUpgrades.TryGetValue(type, out float oldValue);
        accumulatedUpgrades[type] = oldValue + value;

        AddStatValue(playerStats, type, value);

        // 升最大生命的同时回补等量血量
        if (type == UpgradeStatType.maxHealth)
        {
            currentHealth = Mathf.Min(currentHealth + value, playerStats.maxHealth);
        }
    }

    /// <summary>
    /// 商店购买道具：加成立即写入当前属性，并记录进背包供道具栏显示。
    /// 加成同时进入累计字典，换角色时同样会重放；tier 决定加成放大倍数（I 级为 1 倍）。
    /// </summary>
    public void AddItem(Stats_ItemGoods item, int tier = 0)
    {
        if (item == null) return;

        ownedItems.Add(item);

        float multiplier = Stats_ItemGoods.TierValueMultiplier(tier);
        if (item.statModifiers != null)
        {
            foreach (ItemStatModifier modifier in item.statModifiers)
            {
                if (modifier == null) continue;
                ApplyUpgradeStat(modifier.statType, modifier.value * multiplier);
            }
        }

        EventCenter.GetInstance().EventTrigger(ItemChangedEvent);
        Debug.Log($"Player: 获得道具 {item.goodsName}（{WeaponBase.TierNames[Mathf.Clamp(tier, 0, WeaponBase.MaxTier)]} 级）");
    }

    /// <summary>
    /// 把一条属性加成直接写入指定角色数据（不做累计记录，供换人时重放已获得的升级）
    /// </summary>
    void AddStatValue(Stats_Player stats, UpgradeStatType type, float value)
    {
        if (stats == null || value == 0f) return;

        switch (type)
        {
            case UpgradeStatType.maxHealth:
                stats.maxHealth += value;
                break;
            case UpgradeStatType.moveSpeed:
                stats.moveSpeed += value;
                break;
            case UpgradeStatType.hpRegeneration:
                stats.hpRegeneration += value;
                break;
            case UpgradeStatType.attackSpeed:
                stats.attackSpeed += value;
                break;
            case UpgradeStatType.range:
                stats.range += value;
                break;
            case UpgradeStatType.rangeMelee:
                stats.rangeMelee += value;
                break;
            case UpgradeStatType.percentDamage:
                stats.percentDamage += value;
                break;
            case UpgradeStatType.attackPower:
                stats.attackPower += value;
                break;
            case UpgradeStatType.projectileSpeed:
                stats.projectileSpeed += value;
                break;
            default:
                Debug.LogWarning($"Player.AddStatValue：未处理的升级属性类型 {type}");
                break;
        }
    }

    /// <summary>
    /// 应用角色外观：把身体贴图替换为所选角色的全身外观图，并隐藏独立五官（眼睛/嘴巴）
    /// </summary>
    void ApplyAppearance(Stats_Player playerMode)
    {
        // 找到 Body 的 SpriteRenderer
        Transform spriteT = transform.Find("Sprite");
        if (spriteT == null) return;
        Transform bodyT = spriteT.Find("Body");
        if (bodyT == null) return;
        SpriteRenderer bodySr = bodyT.GetComponent<SpriteRenderer>();
        if (bodySr == null) return;

        // 隐藏独立五官部件（外观已合并进全身贴图）
        foreach (Transform child in bodyT)
        {
            if (child.name.EndsWith("_eyes") || child.name.EndsWith("_mouth"))
            {
                child.gameObject.SetActive(false);
            }
        }

        // 加载并替换身体贴图（外观路径优先，留空则不更换）
        string appearPath = playerMode.appearancePath;
        if (string.IsNullOrEmpty(appearPath))
        {
            Debug.Log($"Player: 角色 {playerMode.StatID} 未配置 appearancePath，保留默认身体贴图");
            return;
        }
        Sprite appearSprite = Resources.Load<Sprite>(appearPath);
        if (appearSprite != null)
        {
            bodySr.sprite = appearSprite;
        }
        else
        {
            Debug.LogWarning($"Player: 未找到角色外观贴图 {appearPath}，保留默认身体贴图");
        }
    }

    void Update()
    {
        // 生命再生：波次进行中每秒恢复 hpRegeneration 点（升级词条"肺"）
        if (!dead
            && playerStats != null && playerStats.hpRegeneration > 0f
            && currentHealth < playerStats.maxHealth
            && LevelManager.Instance != null && LevelManager.Instance.IsWaveActive())
        {
            currentHealth = Mathf.Min(currentHealth + playerStats.hpRegeneration * Time.deltaTime, playerStats.maxHealth);
        }

        if (canMove)
        {
            if (dead)
            {
                SetVelocity(0, 0);
                anim.SetFloat("velocity", 0);
                return;
            }

            Move();
        }

        else
        {
            if (rb.velocity != Vector2.zero)
            {
                SetVelocity(0, 0);
                anim.SetFloat("velocity", 0);
            }
            return;
        }

    }

    /// <summary>
    /// 每次回合（波次）开始时，Player 回到地图 (0,0,0) 位置开始
    /// </summary>
    void OnWaveStarted(Stats_Wave waveData)
    {
        ResetLocation();
    }

    /// <summary>
    /// 从存档恢复玩家状态（角色、已拥有道具、累计升级、血量），供 SaveManager.LoadAndContinue 调用。
    /// 内部复用 LoadCharacter：它会克隆角色 SO 并把 accumulatedUpgrades 重放到克隆体上，
    /// 因此只需先填入存档的道具与升级，再正常加载即可完整还原属性。
    /// </summary>
    /// <param name="character">存档对应的角色资产</param>
    /// <param name="items">已拥有道具列表</param>
    /// <param name="upgrades">已累计升级加成</param>
    /// <param name="health">存档时的当前血量</param>
    public void RestoreState(Stats_Player character, List<Stats_ItemGoods> items,
                             Dictionary<UpgradeStatType, float> upgrades, float health)
    {
        ownedItems.Clear();
        accumulatedUpgrades.Clear();

        if (items != null)
        {
            foreach (Stats_ItemGoods item in items)
            {
                if (item != null) ownedItems.Add(item);
            }
        }
        if (upgrades != null)
        {
            foreach (var pair in upgrades)
            {
                accumulatedUpgrades[pair.Key] = pair.Value;
            }
        }

        // clearUpgrades=false：保留刚填入的道具与升级，让 LoadCharacter 重放
        LoadCharacter(character, false);

        // LoadCharacter 会满血，覆盖回存档时的血量（血条 UI 每帧轮询 GetPlayerHealthInfo，无需事件）
        currentHealth = Mathf.Clamp(health, 0f, playerStats != null ? playerStats.maxHealth : health);

        EventCenter.GetInstance().EventTrigger(ItemChangedEvent);
    }

    private void ResetLocation()
    {
        // 计算传送位移量，用于同步瞬移 Cinemachine 相机
        Vector3 delta = Vector3.zero - transform.position;

        transform.position = Vector3.zero;
        if (rb != null) rb.velocity = Vector2.zero;//清空速度，防止传送后残留移动

        // 让 Cinemachine 相机跟随瞬移（否则相机会因阻尼慢慢飘回玩家位置，导致玩家不在画面中心）
        if (delta.sqrMagnitude > 0.0001f)
        {
            var vcam = FindObjectOfType<CinemachineVirtualCamera>();
            if (vcam != null)
            {
                vcam.OnTargetObjectWarped(transform, delta);
            }
        }
    }

    #region 受击白光逻辑
    /// <summary>
    /// 初始化受击白光：收集 Sprite 节点下的全部精灵渲染器（身体+双腿），
    /// 并为它们指定同一个带闪白参数的材质实例（精灵贴图仍由 SpriteRenderer 逐渲染器提供）
    /// </summary>
    void InitHitFlash()
    {
        Transform spriteT = transform.Find("Sprite");
        if (spriteT == null)
        {
            Debug.LogError("Player: 未找到 Sprite 子节点，受击白光不可用");
            return;
        }

        // 包含未激活的渲染器（旧五官等部件），未激活者本身不显示，不影响效果
        flashRenderers = spriteT.GetComponentsInChildren<SpriteRenderer>(true);

        Shader flashShader = Shader.Find(FlashShaderName);
        if (flashShader == null)
        {
            Debug.LogError($"Player: 未找到闪白着色器 {FlashShaderName}，请检查 SpriteFlash.shader 是否在工程内");
            return;
        }

        flashMaterial = new Material(flashShader);
        flashMaterial.SetFloat(FlashAmountPropertyID, 0f);
        foreach (SpriteRenderer sr in flashRenderers)
        {
            sr.sharedMaterial = flashMaterial;
        }
    }

    /// <summary>
    /// 设置闪白强度：0=原色，1=纯白
    /// </summary>
    void SetFlashAmount(float amount)
    {
        if (flashMaterial != null)
        {
            flashMaterial.SetFloat(FlashAmountPropertyID, amount);
        }
    }

    /// <summary>
    /// 播放受击白光：在原色与纯白之间快速切换 hitFlashCount 次
    /// </summary>
    void PlayHitFlash()
    {
        if (flashMaterial == null) return;

        // 连续受击时结束上一次闪烁，重新开始
        if (hitFlashCoroutine != null)
        {
            StopCoroutine(hitFlashCoroutine);
        }
        hitFlashCoroutine = StartCoroutine(HitFlashCoroutine());
    }

    IEnumerator HitFlashCoroutine()
    {
        for (int i = 0; i < hitFlashCount; i++)
        {
            SetFlashAmount(1f);//变白
            yield return new WaitForSeconds(hitFlashOnTime);
            SetFlashAmount(0f);//恢复原色
            yield return new WaitForSeconds(hitFlashOffTime);
        }
        SetFlashAmount(0f);//协程结束时确保恢复原色
        hitFlashCoroutine = null;
    }

    private void OnDestroy()
    {
        // 还原渲染器材质并销毁运行时创建的材质实例，避免泄漏
        if (flashRenderers != null)
        {
            foreach (SpriteRenderer sr in flashRenderers)
            {
                if (sr != null && sr.sharedMaterial == flashMaterial)
                {
                    sr.sharedMaterial = null;//置空后 SpriteRenderer 会回退到默认精灵材质
                }
            }
        }
        if (flashMaterial != null)
        {
            Destroy(flashMaterial);
        }
    }
    #endregion

    public void Hit(float damage)
    {
        // 旧的 Animator 受击动画（Player_Hit）已移除，改为全身白光闪烁
        PlayHitFlash();
        AudioManager.PlaySfx("player_hurt");

        currentHealth=Mathf.Clamp(currentHealth-damage,0,playerStats.maxHealth);

        // 玩家受伤反馈：明显震屏 + 短顿帧
        PlayerFollow.Shake(0.22f, 0.2f);
        HitStop.Play(0.05f);

        if (currentHealth <= 0)
        { Die(); }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (canMove)
        {
            if (collision.gameObject.CompareTag("Enemy"))
            {
                //撞到敌人则玩家受伤，该敌人属于"撞死"而非被击杀，不掉落金钱
                var enemy = collision.gameObject.GetComponent<Enemy>();
                var damage = enemy.enemyStats.attackPower;
                Hit(damage);
                enemy.dropMoneyOnDeath = false;
                enemy.Die();
            }
        }

    }

    private void FixedUpdate()
    {
        if (canMove)
        {
            if (playerStats != null)
            {
                var moveSpeed = playerStats.moveSpeed;
                SetVelocity(moveHorizontal * moveSpeed, moveVertical * moveSpeed);
            }
        }

        else
        { return; }
    }

    public void Die()
    {
        dead = true;
        AudioManager.PlaySfx("game_over");

        //Call game failed
        EventCenter.GetInstance().EventTrigger("GameFailed");
    }

    /// <summary>
    /// 结算面板"重新开始"：清除死亡状态并回满血，让玩家重新参战。
    /// </summary>
    public void ReviveForRestart()
    {
        dead = false;
        if (playerStats != null) currentHealth = playerStats.maxHealth;
    }

    public PlayerHealthInfo GetPlayerHealthInfo()
    {
        PlayerHealthInfo playerHealthInfo = new PlayerHealthInfo();
        if (playerStats != null)
        {
            playerHealthInfo.maxHealth = playerStats.maxHealth;
            playerHealthInfo.currentHealth = currentHealth;

        }
        else
        {
            Debug.LogError($"Player:{playerStats}为空，请检查！");
        }
        return playerHealthInfo;
    }
}

public struct PlayerHealthInfo
{
    public float currentHealth;
    public float maxHealth;
}
