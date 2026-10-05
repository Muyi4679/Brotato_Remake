using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Weapon_Ranged :WeaponBase
{
    protected override void Update()
    {
        base.Update();
        if (LevelManager.Instance.IsWaveActive())
        { Shooting(); }
        }

    protected void Shooting() //¿ª»ð
    {
        if (closestEnemy == null)
        {
            return;
        }
        timeSinceLastShot += Time.deltaTime;
        if (timeSinceLastShot >= fireRate)
        {
            Shoot();
            timeSinceLastShot = 0;
        }

    }

    protected void Shoot()
    {
        CreateManager.GetInstance().CreateBullet("Bullet_laser", bulletGameObject, muzzlePosition.position, direction, (bullet) =>
        {
            bullet.transform.rotation = transform.rotation;
        });
    }
}
