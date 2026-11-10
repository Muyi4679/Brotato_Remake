using System.Collections;
using UnityEngine;

/// <summary>
/// 顿帧（hit stop）：命中/击杀瞬间把 timeScale 压到极低一小段真实时间，强化打击感。
/// 暂停（timeScale = 0）期间不会生效，也不会在恢复时误把暂停解掉。
/// </summary>
public static class HitStop
{
    static Host host;

    public static void Play(float duration)
    {
        if (duration <= 0f) return;
        if (Time.timeScale <= 0f) return;//暂停中不插入顿帧

        if (host == null)
        {
            GameObject go = new GameObject("HitStopHost");
            Object.DontDestroyOnLoad(go);
            host = go.AddComponent<Host>();
        }
        host.Run(duration);
    }

    class Host : MonoBehaviour
    {
        Coroutine routine;

        public void Run(float duration)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(DoHitStop(duration));
        }

        IEnumerator DoHitStop(float duration)
        {
            float scaleBefore = Time.timeScale;
            Time.timeScale = 0.05f;

            yield return new WaitForSecondsRealtime(duration);

            // 这段时间内如果游戏被暂停（timeScale 变成 0），保持暂停，不要恢复
            if (Mathf.Approximately(Time.timeScale, 0.05f))
            {
                Time.timeScale = scaleBefore;
            }
            routine = null;
        }
    }
}
