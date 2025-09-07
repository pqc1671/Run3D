using UnityEngine;

[DisallowMultipleComponent]
public class Highlightable : MonoBehaviour
{
    [Header("Allow highlight")]
    public bool allowHighlight = true;

    [Header("Hover style")]
    public Color hoverColor = Color.yellow;
    [Range(0f, 10f)] public float hoverWidth = 4f;
    public Outline.Mode hoverMode = Outline.Mode.OutlineVisible;

    [Header("Turn-off behavior")]
    [Tooltip("Bật = tắt/bật hẳn Outline.enabled như Text. Tắt = giữ enabled nhưng Width=0 để ẩn (mượt/perf tốt).")]
    public bool hardToggleLikeText = false;   // 👈 Bật để “tắt như text”
    [Tooltip("Chỉ dùng khi hardToggleLikeText = false")]
    public float offWidth = 0f;

    private Outline outline;
    private bool isHovered;

    void Awake()
    {
        outline = GetComponent<Outline>();
        if (!outline) outline = GetComponentInParent<Outline>();

        if (!outline) return;

        // Chuẩn bị trạng thái ban đầu
        if (hardToggleLikeText)
        {
            outline.enabled = false; // tắt hẳn như text
        }
        else
        {
            outline.enabled = true;  // bật sẵn để tránh add/remove materials
            outline.OutlineWidth = offWidth; // “ẩn” bằng width=0
        }
        isHovered = false;
    }

    public void ApplyHover()
    {
        if (!allowHighlight || !outline) return;
        if (isHovered) return; // tránh re-apply mỗi frame

        isHovered = true;

        // Set style trước khi bật
        outline.OutlineColor = hoverColor;
        outline.OutlineMode = hoverMode;

        if (hardToggleLikeText)
        {
            outline.enabled = true; // bật hẳn khi aim vào
        }
        else
        {
            outline.OutlineWidth = hoverWidth; // hiện bằng width
        }
    }

    public void ClearHover()
    {
        if (!outline) return;
        if (!isHovered) return;

        isHovered = false;

        if (hardToggleLikeText)
        {
            outline.enabled = false; // tắt hẳn khi rời raycast
        }
        else
        {
            outline.OutlineWidth = offWidth; // ẩn bằng width=0
        }
    }
}
