using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EffectDisappear : MonoBehaviour
{
    public void Disappear() 
    {
        PoolManager.GetInstance().PushObj(gameObject.name,gameObject);
    }
}
