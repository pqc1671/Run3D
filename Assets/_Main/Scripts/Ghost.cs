using System.Collections;
using UnityEngine;

public class GhostPhasingAI : MonoBehaviour
{
    public enum GhostState { Stalk, PhaseChase, JumpScare, Cooldown, Hidden }

    [Header("Refs")]
    [SerializeField] private Transform player;
    [SerializeField] private Camera playerCam;              // nếu null sẽ lấy Camera.main
    [SerializeField] private Renderer[] renderers;          // tất cả renderer của ghost để fade

    [Header("Movement")]
    [SerializeField] private float chaseSpeed = 4.5f;       // tốc độ đuổi bình thường (xuyên tường)
    [SerializeField] private float burstSpeed = 10f;        // tốc độ bứt khi jumpscare
    [SerializeField] private float hoverHeight = 0.0f;      // nếu > 0, giữ độ cao cách mặt đất
    [SerializeField] private LayerMask groundMask = ~0;     // mask mặt đất để raycast lấy chiều cao

    [Header("Behavior distances")]
    [SerializeField] private float desiredDistance = 6.0f;  // khoảng cách “lảng vảng” (stalk)
    [SerializeField] private float scareDistance = 2.0f;    // đủ gần để lao qua người (jumpscare)
    [SerializeField] private float teleportBehindDistance = 7.0f; // khoảng cách spawn phía sau người chơi

    [Header("Teleport")]
    [SerializeField] private bool allowTeleport = true;
    [SerializeField] private float teleportInterval = 4.0f; // nhảy vị trí định kỳ
    [SerializeField] private float lateralJitter = 1.5f;    // lệch ngang khi teleport sau lưng

    [Header("Visibility rules")]
    [SerializeField] private bool avoidAppearingInView = true; // không teleport vào trong tầm nhìn
    [SerializeField] private float fovPadding = 8f;            // “chừa mép” FOV khi kiểm tra in-view

    [Header("Jump Scare")]
    [SerializeField] private float jumpScareDuration = 0.8f; // thời gian lao qua người rồi biến mất
    [SerializeField] private float cooldownAfterScare = 2.0f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip jumpScareSfx;

    [Header("Appearance")]
    [Range(0f, 1f)] public float visibleAlpha = 0.9f;       // độ trong mờ khi xuất hiện
    [Range(0f, 1f)] public float hiddenAlpha = 0.0f;        // khi ẩn
    [SerializeField] private float fadeDuration = 0.2f;     // fade in/out

    [Header("Debug")]
    [SerializeField] private bool drawGizmos = true;

    private GhostState state = GhostState.Hidden;
    private float teleportTimer;
    private float stateTimer;
    private MaterialPropertyBlock _mpb;
    private static readonly int _Color = Shader.PropertyToID("_Color");

    void Reset()
    {
        audioSource = GetComponent<AudioSource>();
    }

    void Awake()
    {
        if (!playerCam) playerCam = Camera.main;
        _mpb = new MaterialPropertyBlock();
        SetAlphaImmediate(hiddenAlpha);
        state = GhostState.Hidden;
    }

    void OnEnable()
    {
        // bắt đầu rình mò
        Appear();
        SetState(GhostState.Stalk);
    }

    void Update()
    {
        if (!player) return;

        stateTimer += Time.deltaTime;
        teleportTimer += Time.deltaTime;

        switch (state)
        {
            case GhostState.Stalk:
                TickStalk();
                break;

            case GhostState.PhaseChase:
                TickPhaseChase();
                break;

            case GhostState.JumpScare:
                // được điều khiển bởi coroutine; giữ nguyên
                break;

            case GhostState.Cooldown:
                if (stateTimer >= cooldownAfterScare)
                {
                    // quay lại stalk (ẩn → teleport sau lưng → hiện)
                    SetState(GhostState.Stalk);
                }
                break;

            case GhostState.Hidden:
                // chờ xuất hiện (hiếm khi dùng vì mình auto Appear() ở OnEnable)
                break;
        }
    }

    // =============== STATE LOGIC ===============

    void TickStalk()
    {
        // giữ khoảng cách mong muốn (đi chậm/không lộ liễu)
        Vector3 toPlayer = player.position - transform.position;
        Vector3 planar = new Vector3(toPlayer.x, 0f, toPlayer.z);
        float dist = planar.magnitude;

        if (allowTeleport && teleportTimer >= teleportInterval)
        {
            TryTeleportBehindPlayer();
            teleportTimer = 0f;
        }
        else
        {
            // di chuyển nhẹ để không đứng im (lướt phasing)
            if (dist > desiredDistance + 0.5f)
            {
                MoveTowards(player.position, chaseSpeed * 0.6f);
            }
        }

        // nếu người chơi không nhìn thấy ghost → bắt đầu đuổi sát hơn
        if (!IsInPlayerView())
        {
            SetState(GhostState.PhaseChase);
            return;
        }

        // nếu lỡ đứng quá gần thì lùi nhẹ về desiredDistance
        if (dist < desiredDistance - 0.5f)
        {
            Vector3 away = (transform.position - player.position).normalized;
            MoveTowards(transform.position + away * 2f, chaseSpeed * 0.7f);
        }
    }

    void TickPhaseChase()
    {
        Vector3 toPlayer = player.position - transform.position;
        float dist = new Vector2(toPlayer.x, toPlayer.z).magnitude;

        // tiến lại (xuyên tường)
        MoveTowards(player.position, chaseSpeed);

        // đủ gần để hù?
        if (dist <= scareDistance && !IsInPlayerView())
        {
            StartCoroutine(CoJumpScare());
            return;
        }

        // nếu bị nhìn thấy → rút về stalk (dịch chuyển ra sau lưng nếu cần)
        if (IsInPlayerView())
        {
            SetState(GhostState.Stalk);
        }

        // teleport định kỳ để giữ áp lực
        if (allowTeleport && teleportTimer >= teleportInterval)
        {
            TryTeleportBehindPlayer();
            teleportTimer = 0f;
        }
    }

    IEnumerator CoJumpScare()
    {
        SetState(GhostState.JumpScare);

        // đảm bảo hiện rõ
        yield return FadeTo(visibleAlpha, 0.1f);

        // stinger
        if (audioSource && jumpScareSfx) audioSource.PlayOneShot(jumpScareSfx);

        // mục tiêu: lao xuyên qua người chơi rồi biến mất
        Vector3 start = transform.position;
        Vector3 throughDir = (player.position - start);
        throughDir.y = 0f;
        if (throughDir.sqrMagnitude < 0.01f) throughDir = -player.forward;
        throughDir.Normalize();

        float t = 0f;
        while (t < jumpScareDuration)
        {
            t += Time.deltaTime;
            transform.position += throughDir * burstSpeed * Time.deltaTime;
            FaceTowards(player.position);
            MaintainHover();
            yield return null;
        }

        // ẩn + cooldown
        yield return FadeTo(hiddenAlpha, 0.15f);
        SetState(GhostState.Cooldown);

        // dịch chuyển ra xa một chút để không đâm lại ngay
        TryTeleportBehindPlayer(immediate: true);
    }

    // =============== HELPERS ===============

    void SetState(GhostState s)
    {
        state = s;
        stateTimer = 0f;

        if (state == GhostState.Stalk)
        {
            // nếu đang ẩn → xuất hiện nhẹ
            if (GetCurrentAlpha() <= 0.01f) Appear();
            // đứng ra phía sau lưng nếu đang ở trước mặt
            if (avoidAppearingInView && IsInPlayerView()) TryTeleportBehindPlayer(immediate: true);
        }
    }

    void MoveTowards(Vector3 worldTarget, float speed)
    {
        Vector3 dir = (worldTarget - transform.position);
        dir.y = 0f;
        float step = Mathf.Min(dir.magnitude, speed * Time.deltaTime);
        if (step > 0f)
        {
            transform.position += dir.normalized * step;
            MaintainHover();
            FaceTowards(worldTarget);
        }
    }

    void MaintainHover()
    {
        if (hoverHeight <= 0f) return;

        // raycast xuống để neo theo mặt đất
        Vector3 origin = transform.position + Vector3.up * 2f;
        if (Physics.Raycast(origin, Vector3.down, out var hit, 10f, groundMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 p = transform.position;
            p.y = hit.point.y + hoverHeight;
            transform.position = p;
        }
    }

    void FaceTowards(Vector3 target)
    {
        Vector3 look = target - transform.position; look.y = 0f;
        if (look.sqrMagnitude < 0.001f) return;
        Quaternion rot = Quaternion.LookRotation(look);
        transform.rotation = Quaternion.Slerp(transform.rotation, rot, Time.deltaTime * 6f);
    }

    bool IsInPlayerView()
    {
        if (!playerCam) { playerCam = Camera.main; if (!playerCam) return false; }

        Vector3 vp = playerCam.WorldToViewportPoint(transform.position);
        bool inFront = vp.z > 0f;
        bool inFov = vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;

        if (!avoidAppearingInView) return inFront && inFov;

        // nới biên FOV để “tránh bị thấy”
        float padX = fovPadding / Mathf.Max(1f, playerCam.pixelWidth);
        float padY = fovPadding / Mathf.Max(1f, playerCam.pixelHeight);
        bool inPadded = vp.x > 0f + padX && vp.x < 1f - padX && vp.y > 0f + padY && vp.y < 1f - padY;

        return inFront && inPadded;
    }

    void TryTeleportBehindPlayer(bool immediate = false)
    {
        if (!allowTeleport || !player) return;

        // đặt sau lưng người chơi + lệch ngang ngẫu nhiên
        Vector3 back = -player.forward;
        Vector3 right = player.right;
        Vector3 offset = back * teleportBehindDistance + right * Random.Range(-lateralJitter, lateralJitter);
        Vector3 target = player.position + offset;

        // (tùy chọn) nếu tránh xuất hiện trong tầm nhìn, lặp 3 lần tìm chỗ ngoài FOV
        if (avoidAppearingInView && playerCam)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 test = player.position + back * teleportBehindDistance + right * Random.Range(-lateralJitter, lateralJitter);
                Vector3 vp = playerCam.WorldToViewportPoint(test);
                if (!(vp.z > 0 && vp.x > 0 && vp.x < 1 && vp.y > 0 && vp.y < 1)) { target = test; break; }
            }
        }

        // giữ cao độ hover
        if (hoverHeight > 0f)
        {
            Vector3 origin = target + Vector3.up * 3f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 20f, groundMask))
                target.y = hit.point.y + hoverHeight;
        }
        else
        {
            target.y = transform.position.y;
        }

        if (!immediate && fadeDuration > 0.01f)
        {
            // biến mất → dịch chuyển → hiện lại
            StartCoroutine(CoFadeTeleport(target));
        }
        else
        {
            transform.position = target;
        }
    }

    IEnumerator CoFadeTeleport(Vector3 to)
    {
        yield return FadeTo(hiddenAlpha, fadeDuration * 0.5f);
        transform.position = to;
        yield return FadeTo(visibleAlpha, fadeDuration * 0.5f);
    }

    void Appear()
    {
        StopAllCoroutines();
        StartCoroutine(FadeTo(visibleAlpha, fadeDuration));
    }

    IEnumerator FadeTo(float targetAlpha, float dur)
    {
        float t = 0f;
        float start = GetCurrentAlpha();
        while (t < dur)
        {
            t += Time.deltaTime;
            float a = Mathf.Lerp(start, targetAlpha, dur <= 0f ? 1f : t / dur);
            SetAlphaImmediate(a);
            yield return null;
        }
        SetAlphaImmediate(targetAlpha);
    }

    float GetCurrentAlpha()
    {
        if (renderers == null || renderers.Length == 0) return visibleAlpha;
        renderers[0].GetPropertyBlock(_mpb);
        Color c = _mpb.GetColor(_Color);
        return c.a;
    }

    void SetAlphaImmediate(float a)
    {
        if (renderers == null) return;
        foreach (var r in renderers)
        {
            if (!r) continue;
            r.GetPropertyBlock(_mpb);
            Color c = Color.white;
            if (r.sharedMaterial && r.sharedMaterial.HasProperty(_Color))
                c = r.sharedMaterial.color; // giữ màu gốc
            c.a = a;
            _mpb.SetColor(_Color, c);
            r.SetPropertyBlock(_mpb);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;
        Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, desiredDistance);
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, scareDistance);
        if (player)
        {
            Vector3 back = -player.forward * teleportBehindDistance;
            Gizmos.color = new Color(1, 0, 0, 0.5f);
            Gizmos.DrawLine(player.position, player.position + back);
            Gizmos.DrawWireSphere(player.position + back, 0.3f);
        }
    }
}
