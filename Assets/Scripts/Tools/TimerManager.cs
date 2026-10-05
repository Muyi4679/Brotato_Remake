using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TimerManager : MonoBehaviour
{
    private static TimerManager instance;
    public static TimerManager Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject gameManager = GameObject.Find("GameManager");
                if (!gameManager.TryGetComponent<TimerManager>(out instance))
                    instance = gameManager.AddComponent<TimerManager>();
            }
            return instance;
        }
    }

    #region -- Structures --

    private List<GameTimer> gameTimers = new List<GameTimer>();

    #endregion -- Structures --

    public GameTimer AddTimer(string name, float timeInSecond, Action OnTimerEndCB, bool isReplay = false)
    {
        GameObject timerHandler = GameObject.Find("TimerHandler");
        GameObject timerObj = new GameObject(name);
        if (timerHandler == null)
            timerHandler = new GameObject("TimerHandler");
        timerObj.transform.SetParent(timerHandler.transform, false);
        var timer = timerObj.AddComponent<GameTimer>();
        timer.SetTimer(timeInSecond, OnTimerEndCB, isReplay);
        gameTimers.Add(timer);
        return timer;
    }

    public void RemoveTimer(GameTimer timer)
    {
        if (gameTimers.Contains(timer))
        {
            gameTimers.Remove(timer);
            Destroy(timer.gameObject);
        }
    }
}
