using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameTimer : MonoBehaviour
{
    [SerializeField]
    private float totalTime;
    [SerializeField]
    private float remainingTime;
    private Action OnTimerEnd;
    private bool isReplay;

    public void SetTimer(float timeInSeconds, Action OnTimerEndCB, bool isReplay = false)
    {
        totalTime = timeInSeconds;
        remainingTime = timeInSeconds;
        OnTimerEnd = OnTimerEndCB;
        this.isReplay = isReplay;
    }

    // Update is called once per frame
    void Update()
    {
        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            OnTimerEnd?.Invoke();
            if (isReplay)
            {
                remainingTime = totalTime;
            }
            else
            {
                // 退出播放时 TimerManager 可能已为 null，判空后再回收
                if (TimerManager.Instance != null)
                    TimerManager.Instance.RemoveTimer(this);
            }
        }
    }

    public float GetRemainingTime() => remainingTime;
}
