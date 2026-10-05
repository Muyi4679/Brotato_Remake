using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using UnityEngine.Events;

public class CreateManager : BaseManager<CreateManager>
{
    #region 生成子弹
    /// <summary>
    /// 传入预制体路径，生成一个朝指定方向匀速直线运动的子弹
    /// </summary>
    /// <param name="speedDirecition">速度方向</param>
    public void CreateBullet(string bulletName, string bulletpath, Vector3 location, Vector3 speedDirecition, UnityAction<GameObject> callback)
    {
        DirectlyMoveProjectile proBullet;
        if (PoolManager.GetInstance().CheckObj(bulletName))
        {
            PoolManager.GetInstance().GetObj(bulletName, (bullet) =>
            {
                bullet.transform.position = location;
                if (bullet.TryGetComponent<DirectlyMoveProjectile>(out proBullet))
                {
                    proBullet.GiveBulletSpeed(speedDirecition);
                }
                else
                { Debug.LogError($"BulletManager：{bulletName}找不到相应脚本，请重新配置！"); }
                callback(bullet);

            });

        }
        else
        {
            PoolManager.GetInstance().GetObj(bulletpath, (bullet) =>
            {
                bullet.name = bulletName;
                bullet.transform.position = location;
                if (bullet.TryGetComponent<DirectlyMoveProjectile>(out proBullet))
                {
                    proBullet.GiveBulletSpeed(speedDirecition);
                }
                else
                { Debug.LogError($"BulletManager：{bulletName}找不到相应脚本，请重新配置！"); }
                callback(bullet);

            });

        }
    }
    /// <summary>
    /// 直接传入预制体GameObject，生成一个朝指定方向匀速直线运动的子弹
    /// </summary>
    /// <param name="bulletGameObject"></param>

    public void CreateBullet(string bulletName, GameObject bulletGameObject, Vector3 location, Vector3 speedDirecition, UnityAction<GameObject> callback)
    {
        DirectlyMoveProjectile proBullet;
        if (PoolManager.GetInstance().CheckObj(bulletName))
        {
            PoolManager.GetInstance().GetObj(bulletName, (bullet) =>
            {
                bullet.transform.position = location;
                if (bullet.TryGetComponent<DirectlyMoveProjectile>(out proBullet))
                {
                    proBullet.GiveBulletSpeed(speedDirecition);
                }
                else
                { Debug.LogError($"BulletManager：{bulletName}找不到相应脚本，请重新配置！"); }
                callback(bullet);

            });

        }
        else
        {
            PoolManager.GetInstance().GetObj(bulletGameObject, (bullet) =>
            {
                bullet.name = bulletName;
                bullet.transform.position = location;
                if (bullet.TryGetComponent<DirectlyMoveProjectile>(out proBullet))
                {
                    proBullet.GiveBulletSpeed(speedDirecition);
                }
                else
                { Debug.LogError($"BulletManager：{bulletName}找不到相应脚本，请重新配置！"); }
                callback(bullet);

            });

        }
    }
    #endregion

    #region 普通生成
    /// <summary>
    /// 传入路径生成物体
    /// </summary>

    public void Create(string gameObjectName, string path, Vector3 location,UnityAction<GameObject> callback) 
    {
        if (PoolManager.GetInstance().CheckObj(gameObjectName))
        {
            PoolManager.GetInstance().GetObj(gameObjectName, (bullet) =>
            {
                bullet.transform.position = location;
                callback(bullet);

            });

        }
        else
        {
            PoolManager.GetInstance().GetObj(path, (bullet) =>
            {
                bullet.name = gameObjectName;
                bullet.transform.position = location;
                callback(bullet);

            });

        }
    }
    

    public void Create(string gameObjectName, GameObject go, Vector3 location, UnityAction<GameObject> callback)
    {
        if (PoolManager.GetInstance().CheckObj(gameObjectName))
        {
            PoolManager.GetInstance().GetObj(gameObjectName, (bullet) =>
            {
                bullet.transform.position = location;
                callback(bullet);

            });

        }
        else
        {
            PoolManager.GetInstance().GetObj(go, (bullet) =>
            {
                bullet.name = gameObjectName;
                bullet.transform.position = location;
                callback(bullet);

            });

        }
    }

    #endregion
}

