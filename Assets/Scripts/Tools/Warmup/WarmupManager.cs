using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 启动预热：把"只发生一次"的重开销从进入战斗时移到主标题界面，避免开打后卡几秒。
/// 1. 字体：中文动态字体的图集是第一次排版时才生成的，这里把所有 UI 文本的字符提前请求一遍；
/// 2. 预制体：敌人/子弹/特效/金钱各实例化一次再回池，提前完成 Resources 加载与脚本初始化；
/// 3. 音频：把音频库里的 clip 全部以 0 音量播一次，提前完成解码。
/// 通过 [RuntimeInitializeOnLoadMethod] 自动创建，不需要挂到场景物体上，也不改动场景文件。
/// </summary>
public class WarmupManager : MonoBehaviour
{
    const string EnemyStatsPath = "ScriptableObject/Character/Enemy";
    const string EffectPrefabPath = "Prefab/Effect";
    const string MoneyPrefabPath = "Prefab/Money";
    const string GoodsPath = "ScriptableObject/Goods";

    // 每次启动只预热一次（重开场景不重复做）
    static bool warmedUp;

    // 预热用的临时实例及其对象池键值，预热结束后统一回池
    readonly List<GameObject> warmObjects = new List<GameObject>();
    readonly List<string> warmKeys = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (warmedUp) return;
        warmedUp = true;

        GameObject go = new GameObject("[Warmup]");
        DontDestroyOnLoad(go);
        go.AddComponent<WarmupManager>();
    }

    IEnumerator Start()
    {
        // 先让主标题界面完整显示一帧，预热不和场景初始化抢同一帧
        yield return null;

        yield return WarmupFonts();
        yield return WarmupPrefabs();
        WarmupAudio();

        Destroy(gameObject);
    }

    #region 字体
    IEnumerator WarmupFonts()
    {
        // 包含未激活的物体：商店、结算、设置面板里的文本平时都是隐藏的，但一样要提前生成字形
        Text[] texts = FindObjectsOfType<Text>(true);

        int handled = 0;
        foreach (Text text in texts)
        {
            RequestGlyphs(text);
            if (++handled % 20 == 0) yield return null;
        }

        // 商品名/描述是运行时才填进文本的，按"描述类文本"所用的字体与字号再请求一遍
        List<Text> descriptionTexts = new List<Text>();
        foreach (Text text in texts)
        {
            if (text != null && text.gameObject.name.IndexOf("escription", StringComparison.OrdinalIgnoreCase) >= 0)
                descriptionTexts.Add(text);
        }
        if (descriptionTexts.Count == 0) yield break;

        foreach (Stats_Goods goods in Resources.LoadAll<Stats_Goods>(GoodsPath))
        {
            if (goods == null) continue;

            foreach (Text text in descriptionTexts)
            {
                if (text.font == null) continue;
                if (!string.IsNullOrEmpty(goods.goodsName))
                    text.font.RequestCharactersInTexture(goods.goodsName, text.fontSize, text.fontStyle);
                if (!string.IsNullOrEmpty(goods.description))
                    text.font.RequestCharactersInTexture(goods.description, text.fontSize, text.fontStyle);
            }
            yield return null;
        }
    }

    static void RequestGlyphs(Text text)
    {
        if (text == null || text.font == null || string.IsNullOrEmpty(text.text)) return;
        text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
    }
    #endregion

    #region 预制体
    IEnumerator WarmupPrefabs()
    {
        // 敌人：Stats_Enemy 直接持有预制体，池键用 enemyID（与 EnemyManager 保持一致）
        foreach (Stats_Enemy enemy in Resources.LoadAll<Stats_Enemy>(EnemyStatsPath))
        {
            if (enemy == null || enemy.enemyGameObject == null) continue;
            AddWarmObject(enemy.enemyGameObject, enemy.enemyID);
            yield return null;
        }

        // 子弹与特效都在该目录下，池键用预制体名（与 CreateManager / CreateBullet 的用法一致）
        foreach (GameObject prefab in Resources.LoadAll<GameObject>(EffectPrefabPath))
        {
            if (prefab == null) continue;
            AddWarmObject(prefab, prefab.name);
            yield return null;
        }

        // 金钱：池键同样用预制体名（与 MoneyManager 保持一致）
        foreach (GameObject prefab in Resources.LoadAll<GameObject>(MoneyPrefabPath))
        {
            if (prefab == null) continue;
            AddWarmObject(prefab, prefab.name);
            yield return null;
        }

        // 让实例跑完 Awake/OnEnable/Start，贴图与材质也在这帧完成加载
        yield return null;

        for (int i = 0; i < warmObjects.Count; i++)
        {
            GameObject obj = warmObjects[i];
            // 已经自己回池的（例如子弹飞出边界被回收）不再重复压入，
            // 否则池里会存着同一个实例的两份引用，之后可能被同时取出来两次
            if (obj == null || !obj.activeSelf) continue;
            PoolManager.GetInstance().PushObj(warmKeys[i], obj);
        }

        warmObjects.Clear();
        warmKeys.Clear();
    }

    void AddWarmObject(GameObject prefab, string key)
    {
        if (string.IsNullOrEmpty(key)) key = prefab.name;
        // 池里已经有同类实例时不必再创建
        if (PoolManager.GetInstance().CheckObj(key)) return;

        GameObject obj = Instantiate(prefab);
        obj.name = key;
        // 放到场地外，避免在标题界面上闪现一帧
        obj.transform.position = new Vector3(0f, -1000f, 0f);

        warmObjects.Add(obj);
        warmKeys.Add(key);
    }
    #endregion

    #region 音频
    void WarmupAudio()
    {
        AudioManager audio = AudioManager.Instance;
        if (audio == null || audio.library == null) return;

        // 直接解码进内存，不走 AudioSource，避免播放通道激活时的咔嗒声
        foreach (AudioLibrary.Entry entry in audio.library.entries)
        {
            if (entry == null || entry.clips == null) continue;
            foreach (AudioClip clip in entry.clips)
            {
                if (clip != null && clip.loadType == AudioClipLoadType.DecompressOnLoad)
                    clip.LoadAudioData();
            }
        }
    }
    #endregion
}
