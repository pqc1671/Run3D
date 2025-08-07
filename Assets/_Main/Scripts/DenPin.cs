using System;
using UnityEngine;

public class DenPin : MonoBehaviour
{
    private bool isHolding;
    private bool canGrab;
    [SerializeField] Player player;

    public bool IsHolding
    {
        get { return isHolding; }
        set { isHolding = value; }
    }
    private void Update()
    {
        if(canGrab)
        {
            if (Input.GetKeyDown(KeyCode.F))
            {
                player.denPin.SetActive(true);
            }
        }
    }
    private void OnTriggerEnter(Collider other)
    {
        canGrab = true;
    }

    private void OnTriggerExit(Collider other)
    {
        canGrab = false;
    }
}
