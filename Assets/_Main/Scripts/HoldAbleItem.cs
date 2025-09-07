using UnityEngine;

public enum SimpleItemType { Torch, Key,Door }

[RequireComponent(typeof(Collider))]
public class HoldableItem : MonoBehaviour
{
    public SimpleItemType type;

    [Header("Held pose (local)")]
    public Vector3 localPos;
    public Vector3 localEuler;

    [HideInInspector] public Rigidbody rb;
    [HideInInspector] public Collider col;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        if (col != null) col.isTrigger = false; // item va chạm bình thường
    }

    public void OnPickedUp()
    {
        if (rb)
        {
            rb.isKinematic = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        if (col) col.enabled = false; // tránh kẹt khi gắn vào tay
    }

    public void OnDropped()
    {
        if (rb) rb.isKinematic = false;
        if (col) col.enabled = true;
    }
}
