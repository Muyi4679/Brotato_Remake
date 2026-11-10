using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_BabyAlien :Enemy
{
    protected override void Start()
    {
        base.Start();
        EnemyStatChoose("BabyAlien_0");
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
    }

    protected override void Update()
    {
        base.Update();
    }
}
