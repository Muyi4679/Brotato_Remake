using UnityEngine;

public class PlayerFollow : MonoBehaviour
{
    static float shakeAmplitude;//本次震屏的最大偏移（世界单位）
    static float shakeDuration;//总时长
    static float shakeRemaining;//剩余时长

    Player player;
    Vector3 offset;

    /// <summary>
    /// 屏幕震动：幅度单位是世界单位（正交相机下 1 单位约等于 1/10 屏幕高度）。
    /// </summary>
    public static void Shake(float amplitude, float duration)
    {
        if (duration <= 0f || amplitude <= 0f) return;

        // 新的震动更强或更久时覆盖旧的，弱的震动不会打断强的
        if (amplitude >= shakeAmplitude || shakeRemaining <= 0f)
        {
            shakeAmplitude = amplitude;
            shakeDuration = duration;
            shakeRemaining = duration;
        }
    }

    private void Awake()
    {
        player = transform.parent.GetComponentInChildren<Player>();
        offset = transform.position - player.transform.position;
    }

    private void Update()
    {
        Vector3 basePosition = player.transform.position + offset;
        transform.position = basePosition + GetShakeOffset();
    }

    Vector3 GetShakeOffset()
    {
        if (shakeRemaining <= 0f) return Vector3.zero;

        shakeRemaining -= Time.unscaledDeltaTime;
        if (shakeRemaining <= 0f)
        {
            shakeAmplitude = 0f;
            return Vector3.zero;
        }

        // 按剩余时间线性衰减，衰减得比线性稍快一点，收尾更干净
        float falloff = Mathf.Clamp01(shakeRemaining / shakeDuration);
        float amplitude = shakeAmplitude * falloff * falloff;

        return new Vector3(Random.Range(-amplitude, amplitude), Random.Range(-amplitude, amplitude), 0f);
    }
}
