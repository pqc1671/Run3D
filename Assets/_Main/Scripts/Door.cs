using DG.Tweening;
using UnityEngine;

public class Door : MonoBehaviour
{
    public bool isDoorNeedingKey = false;
    bool isOpen = false;
    public void Open()
    {
        if(isOpen) return;
        isOpen = true;
        transform.DORotate(new Vector3(0, -90, 0), 1f, RotateMode.WorldAxisAdd);
    }

}
