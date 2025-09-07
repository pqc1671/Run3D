using TMPro;
using UnityEngine;

public class PlayerRaycastPickup : MonoBehaviour
{
    [Header("Refs")]
    public Transform handSlot;
    public Camera cam;

    [Header("Raycast settings")]
    public float maxDistance = 2.2f;
    public float sphereRadius = 0.15f;
    public LayerMask itemMask; // PHẢI bao gồm layer của Door/Key/Torch

    [Header("Drop impulse")]
    public float forwardPush = 1.5f;
    public float upwardPush = 0.4f;

    [Header("UI")]
    public TextMeshProUGUI textKey;
    public GameObject imageKey;
    public TextMeshProUGUI textOpenDoor;
    public TextMeshProUGUI textInteract; // "Press F ..."

    [Header("State")]
    public HoldableItem current;

    // Hover state (để tắt highlight khi rời raycast)
    private Highlightable lastHighlight;

    void Awake()
    {
        if (!cam) cam = Camera.main;
    }

    void Start()
    {
        //ShowKeyText();
        if (textOpenDoor) textOpenDoor.gameObject.SetActive(false);
        if (textInteract) textInteract.gameObject.SetActive(false);
    }

    void Update()
    {
        // ===== 1) Raycast để hiển thị Outline + "Press F" =====
        RaycastHit hit;
        bool hasHit = TryGetHit(out hit);

        if (hasHit)
        {
            // --- HIGHLIGHT (bật khi trúng, tắt khi rời) ---
            var hl = hit.collider.GetComponentInParent<Highlightable>();
            if (hl && hl.allowHighlight)
            {
                if (lastHighlight && lastHighlight != hl)
                    lastHighlight.ClearHover();

                var go = hl.gameObject;
                hl.hoverColor = Color.green;
                hl.hoverWidth = 5f;
                hl.hoverMode = Outline.Mode.OutlineVisible;

                hl.ApplyHover();
                lastHighlight = hl;
            }
            else
            {
                if (lastHighlight) { lastHighlight.ClearHover(); lastHighlight = null; }
            }

            // --- TEXT "Press F ..." ---
            if (textInteract)
            {
                string msg = "";
                var holdable = hit.collider.GetComponentInParent<HoldableItem>();
                if (holdable)
                {
                    if (holdable.CompareTag("Key")) msg = "Press [F] to pick up Key";
                    else if (holdable.CompareTag("Torch"))
                        msg = (current == holdable) ? "Press [F] to drop Torch" : "Press [F] to pick up Torch";
                    else if (holdable.CompareTag("Door")) msg = "Press [F] to open Door";
                }
                else
                {
                    // Không có Holdable nhưng có thể là Door thuần (chỉ có component Door)
                    var door = hit.collider.GetComponentInParent<Door>();
                    if (door) msg = "Press [F] to open Door";
                }

                if (!string.IsNullOrEmpty(msg))
                {
                    textInteract.text = msg;
                    textInteract.gameObject.SetActive(true);
                }
                else textInteract.gameObject.SetActive(false);
            }
        }
        else
        {
            // Rời raycast -> tắt highlight + ẩn text
            if (lastHighlight) { lastHighlight.ClearHover(); lastHighlight = null; }
            if (textInteract) textInteract.gameObject.SetActive(false);
        }

        // ===== 2) Xử lý phím F =====
        if (Input.GetKeyDown(KeyCode.F))
        {
            if (!hasHit) return;

            // Ưu tiên: Cửa (bắt theo component Door)
            var door = hit.collider.GetComponentInParent<Door>();
            if (door != null)
            {
                Debug.Log("Attempting to open door...");

                if (!door.isDoorNeedingKey)
                {
                    door.Open();
                    return;
                }

                int hasKey = PlayerPrefs.GetInt("HasKey", 0);
                Debug.Log($"HasKey = {hasKey}; Door = {door.name}");

                if (hasKey == 1)
                {
                    door.Open();
                }
                else
                {
                    if (textOpenDoor)
                    {
                        textOpenDoor.text = "You need a key to open this door.";
                        textOpenDoor.gameObject.SetActive(true);
                    }
                    ShowKeyText();
                    Invoke(nameof(HideOpenDoorText), 2f);
                }
                return;
            }

            // Không phải cửa -> xử lý Holdable (Key/Torch)
            var target = hit.collider.GetComponentInParent<HoldableItem>();
            if (target == null) return;

            if (target.CompareTag("Key"))
            {
                PlayerPrefs.SetInt("HasKey", 1);
                PlayerPrefs.Save();
                ShowKeyText();

                // Tắt highlight trước khi phá object
                var hlKey = target.GetComponentInParent<Highlightable>();
                if (hlKey) hlKey.ClearHover();
                if (lastHighlight == hlKey) lastHighlight = null;

                Destroy(target.gameObject);
                return;
            }

            if (target.CompareTag("Torch"))
            {
                if (current != null && current != target) DropCurrent(false);
                if (current == target) DropCurrent(true);
                else Pickup(target);
                return;
            }
        }

        // ===== 3) Drop bằng G =====
        if (Input.GetKeyDown(KeyCode.G))
        {
            DropCurrent(true);
        }

        // ===== 4) Debug ray =====
        if (cam)
        {
            Vector3 origin = cam.transform.position;
            Vector3 dir = cam.transform.forward;
            Debug.DrawLine(origin, origin + dir * maxDistance, Color.green);
        }
    }

    void HideOpenDoorText()
    {
        if (textOpenDoor) textOpenDoor.gameObject.SetActive(false);
    }

    bool TryGetHit(out RaycastHit hit)
    {
        hit = default;
        if (!cam) return false;

        Vector3 origin = cam.transform.position;
        Vector3 dir = cam.transform.forward;

        if (Physics.SphereCast(origin, sphereRadius, dir, out hit, maxDistance, itemMask, QueryTriggerInteraction.Ignore))
            return true;
        if (Physics.Raycast(origin, dir, out hit, maxDistance, itemMask, QueryTriggerInteraction.Ignore))
            return true;

        return false;
    }

    // ===== Pickup / Drop / UI =====
    void Pickup(HoldableItem item)
    {
        current = item;
        item.transform.SetParent(handSlot, false);
        item.transform.localPosition = item.localPos;
        item.transform.localEulerAngles = item.localEuler;
        item.OnPickedUp();
    }

    void DropCurrent(bool push)
    {
        if (current == null) return;

        var item = current;
        current = null;

        item.transform.SetParent(null, true);
        item.OnDropped();

        if (push && item.rb)
        {
            var fwd = cam ? cam.transform.forward : transform.forward;
            var impulse = fwd * forwardPush + Vector3.up * upwardPush;
            item.rb.AddForce(impulse, ForceMode.VelocityChange);
        }
    }

    public void ShowKeyText()
    {
        textKey.gameObject.SetActive(true);
        imageKey.SetActive(true);
        if (!textKey) return;
        textKey.text = PlayerPrefs.GetInt("HasKey", 0) == 0 ? "0/1" : "1/1";
    }
}
