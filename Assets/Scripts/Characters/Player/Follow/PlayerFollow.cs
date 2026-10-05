using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerFollow : MonoBehaviour
{
    Player player;
    Vector3 offset;
    private void Awake()
    {
        player = transform.parent.GetComponentInChildren<Player>();
        offset =  transform.position - player.transform.position;
    }
    private void Update()
    {
        transform.position = player.transform.position + offset;
    }
}
