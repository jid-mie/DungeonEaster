using System.Collections;
using UnityEngine;

/// <summary>
/// Bẫy địa hình trong Dungeon (Dungeon Eater.md mục 5.2):
/// 1. FloorSpikes : Bẫy gai sàn chồi lên theo chu kỳ gây sát thương.
/// 2. PoisonMarsh : Vũng đầm lầy độc — làm chậm x2 lần và trừ máu định kỳ (kể cả khi đứng yên).
/// 3. Lava        : Dung nham / Nham thạch (Tầng 4) — gây sát thương bỏng ngay khi dẫm vào và đốt liên tục khi đứng trên đó.
/// Tối ưu hiệu năng cao: Kiểm tra hình học trực tiếp 1-1 giữa Collider của Trap và Collider của HunterPlayer
/// (không quét toàn bộ collider xung quanh, không phụ thuộc Rigidbody Sleep).
/// </summary>
public class Trap : MonoBehaviour
{
    public enum TrapType
    {
        FloorSpikes = 0, // Bẫy gai sàn
        PoisonMarsh = 1, // Vũng đầm lầy độc
        Lava = 2         // Dung nham / Nham thạch (Tầng 4)
    }

    [Header("Loại bẫy")]
    [SerializeField] private TrapType type = TrapType.FloorSpikes;

    [Header("--- Sprites Trạng Thái Bẫy Gai (Tùy chọn) ---")]
    [Tooltip("Sprite khi gai thụt xuống hoàn toàn (An toàn)")]
    [SerializeField] private Sprite retractedSprite;
    [Tooltip("Sprite khi gai nhú nhẹ lên cảnh báo (Warning 0.4s)")]
    [SerializeField] private Sprite warningSprite;
    [Tooltip("Sprite khi bẫy gai chồi lên kích hoạt gây sát thương (Active)")]
    [SerializeField] private Sprite activeSprite;
    [Tooltip("Chuỗi animation chồi gai nếu có nhiều frame")]
    [SerializeField] private Sprite[] popUpAnimationFrames;
    [SerializeField] private float animFrameRate = 0.06f;

    [Header("Cấu hình Bẫy Gai (Floor Spikes)")]
    [SerializeField] private float spikeDamage = 15f;
    [SerializeField] private float spikeCycleTime = 2.5f;
    [SerializeField] private float spikeActiveTime = 1.0f;
    [SerializeField] private float standingTickInterval = 0.4f;

    [Header("Cấu hình Đầm Lầy Độc (Poison Marsh)")]
    [SerializeField] private float poisonDamagePerTick = 5f;
    [SerializeField] private float poisonTickInterval = 1.5f;
    [SerializeField] private float slowMultiplier = 0.5f; // Làm chậm x2 lần
    [Tooltip("Gây 1 tick sát thương ngay khi vừa bước chân vào vũng độc")]
    [SerializeField] private bool poisonDamageOnEnter = true;

    [Header("Cấu hình Dung Nham (Lava)")]
    [SerializeField] private float lavaDamagePerTick = 12f;
    [SerializeField] private float lavaTickInterval = 0.6f;
    [SerializeField] private float lavaSlowMultiplier = 0.75f;

    // Cache chung HunterPlayer cho toàn bộ Trap trong scene để tránh FindObjectOfType lặp lại
    private static HunterPlayer cachedPlayer;
    private static Collider2D cachedPlayerCol;
    private static int cachedPlayerFrame = -1;

    private bool isSpikeActive = false;
    private Collider2D trapCol;
    private SpriteRenderer sr;
    private Coroutine spikeRoutine;

    // Theo dõi timer riêng cho từng Player đang đứng trên Poison / Lava (không bị lỗi Rigidbody Sleep)
    private bool wasPlayerInside = false;
    private float hazardTickTimer = 0f;
    private float nextHazardPollTime = 0f;

    private void Awake()
    {
        trapCol = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        if (trapCol != null) trapCol.isTrigger = true;

        LoadStatsFromJson();
    }

    private void LoadStatsFromJson()
    {
        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetTrapConfig();
        if (cfg == null) return;

        spikeDamage = cfg.spikeDamage;
        spikeCycleTime = cfg.spikeCycleTime;
        spikeActiveTime = cfg.spikeActiveTime;
        standingTickInterval = cfg.standingTickInterval;

        poisonDamagePerTick = cfg.poisonDamagePerTick;
        poisonTickInterval = cfg.poisonTickInterval;
        slowMultiplier = cfg.slowMultiplier;
    }

    private void OnEnable()
    {
        wasPlayerInside = false;
        hazardTickTimer = 0f;
        nextHazardPollTime = 0f;

        if (type == TrapType.FloorSpikes)
        {
            if (spikeRoutine != null) StopCoroutine(spikeRoutine);
            spikeRoutine = StartCoroutine(SpikeCycleRoutine());
        }
    }

    private void OnDisable()
    {
        if (spikeRoutine != null)
        {
            StopCoroutine(spikeRoutine);
            spikeRoutine = null;
        }
        isSpikeActive = false;
        wasPlayerInside = false;
    }

    private void Update()
    {
        if (type != TrapType.PoisonMarsh && type != TrapType.Lava) return;

        // Giữ hiệu ứng làm chậm mượt mỗi frame nếu Player đang đứng trong bẫy,
        // nhưng chỉ kiểm tra lại va chạm hình học mỗi 0.08s khi Player không ở trong hoặc ở xa để tiết kiệm CPU.
        if (!wasPlayerInside && Time.time < nextHazardPollTime) return;
        nextHazardPollTime = Time.time + 0.08f;

        UpdateContinuousHazard();
    }

    /// <summary>
    /// Kiểm tra va chạm hình học trực tiếp 1-1 giữa Trap và HunterPlayer.
    /// Hoạt động chuẩn trên BoxCollider2D, TilemapCollider2D, CompositeCollider2D kể cả khi Player đứng yên.
    /// </summary>
    private void UpdateContinuousHazard()
    {
        if (trapCol == null || !trapCol.enabled) return;

        HunterPlayer player = GetOverlappingPlayerDirect();
        if (player == null)
        {
            wasPlayerInside = false;
            hazardTickTimer = 0f;
            return;
        }

        if (type == TrapType.PoisonMarsh)
        {
            player.ApplyPoisonMarsh(0f, 999f, slowMultiplier);

            if (!wasPlayerInside)
            {
                wasPlayerInside = true;
                hazardTickTimer = 0f;
                if (poisonDamageOnEnter)
                {
                    player.TakeDamage(poisonDamagePerTick);
                }
            }
            else
            {
                hazardTickTimer += Time.deltaTime;
                if (hazardTickTimer >= Mathf.Max(0.15f, poisonTickInterval))
                {
                    hazardTickTimer = 0f;
                    player.TakeDamage(poisonDamagePerTick);
                }
            }
        }
        else if (type == TrapType.Lava)
        {
            if (lavaSlowMultiplier < 0.99f)
            {
                player.ApplyPoisonMarsh(0f, 999f, lavaSlowMultiplier);
            }

            if (!wasPlayerInside)
            {
                wasPlayerInside = true;
                hazardTickTimer = 0f;
                player.TakeDamage(lavaDamagePerTick);
            }
            else
            {
                hazardTickTimer += Time.deltaTime;
                if (hazardTickTimer >= Mathf.Max(0.15f, lavaTickInterval))
                {
                    hazardTickTimer = 0f;
                    player.TakeDamage(lavaDamagePerTick);
                }
            }
        }
    }

    private static bool EnsureCachedPlayer()
    {
        if (cachedPlayer != null && cachedPlayer.isActiveAndEnabled && cachedPlayerCol != null && cachedPlayerCol.enabled)
        {
            return true;
        }

        // Tránh gọi FindObjectOfType nhiều lần trong cùng 1 frame khi hàng chục Trap cùng kiểm tra
        if (cachedPlayerFrame == Time.frameCount) return false;
        cachedPlayerFrame = Time.frameCount;

        cachedPlayer = FindObjectOfType<HunterPlayer>();
        if (cachedPlayer != null)
        {
            cachedPlayerCol = cachedPlayer.GetComponent<Collider2D>();
            if (cachedPlayerCol == null) cachedPlayerCol = cachedPlayer.GetComponentInChildren<Collider2D>();
        }
        else
        {
            cachedPlayerCol = null;
        }

        return cachedPlayer != null && cachedPlayer.isActiveAndEnabled && cachedPlayerCol != null;
    }

    private HunterPlayer GetOverlappingPlayerDirect()
    {
        if (trapCol == null || !trapCol.enabled) return null;
        if (!EnsureCachedPlayer()) return null;

        // Lọc nhanh bằng AABB Bounds trước khi tính Distance hình học (tốn gần như 0 CPU)
        Bounds trapBounds = trapCol.bounds;
        Bounds playerBounds = cachedPlayerCol.bounds;
        if (!trapBounds.Intersects(playerBounds)) return null;

        ColliderDistance2D dist = Physics2D.Distance(cachedPlayerCol, trapCol);
        return (dist.isValid && dist.isOverlapped) ? cachedPlayer : null;
    }

    private IEnumerator SpikeCycleRoutine()
    {
        while (true)
        {
            // 1. Trạng thái thụt gai (An toàn)
            isSpikeActive = false;
            if (IsNearPlayer(18f))
            {
                if (retractedSprite != null && sr != null) sr.sprite = retractedSprite;
                else if (sr != null) sr.color = new Color(0.7f, 0.7f, 0.7f, 0.6f);
            }

            yield return new WaitForSeconds(spikeCycleTime);

            // Nếu ở rất xa màn hình Camera thì bỏ qua bước nháy cảnh báo/chồi gai để tiết kiệm CPU ở Tầng 3
            if (!IsNearPlayer(18f))
            {
                yield return new WaitForSeconds(0.4f + spikeActiveTime);
                continue;
            }

            // 2. Báo hiệu chuẩn bị chồi gai (Warning 0.4s)
            if (warningSprite != null && sr != null) sr.sprite = warningSprite;
            else if (sr != null) sr.color = new Color(1f, 0.5f, 0.5f, 0.9f);

            yield return new WaitForSeconds(0.4f);

            // 3. Chồi gai lên kích hoạt (Active - Gây sát thương)
            isSpikeActive = true;
            if (sr != null) sr.color = Color.white;

            if (popUpAnimationFrames != null && popUpAnimationFrames.Length > 0 && sr != null)
            {
                for (int i = 0; i < popUpAnimationFrames.Length; i++)
                {
                    sr.sprite = popUpAnimationFrames[i];
                    yield return new WaitForSeconds(animFrameRate);
                }
            }
            else if (activeSprite != null && sr != null)
            {
                sr.sprite = activeSprite;
            }

            DamageAnyoneStandingOnTrap();

            float activeTimer = 0f;
            float tickTimer = 0f;

            while (activeTimer < spikeActiveTime)
            {
                activeTimer += Time.deltaTime;
                tickTimer += Time.deltaTime;

                if (tickTimer >= standingTickInterval)
                {
                    tickTimer = 0f;
                    DamageAnyoneStandingOnTrap();
                }

                yield return null;
            }
        }
    }

    private bool IsNearPlayer(float maxRange)
    {
        if (!EnsureCachedPlayer()) return true;
        Vector2 delta = (Vector2)cachedPlayer.transform.position - (Vector2)transform.position;
        return delta.sqrMagnitude <= maxRange * maxRange;
    }

    private void DamageAnyoneStandingOnTrap()
    {
        if (trapCol == null || !isSpikeActive) return;

        var player = GetOverlappingPlayerDirect();
        if (player != null)
        {
            player.TakeDamage(spikeDamage);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (type != TrapType.FloorSpikes || !isSpikeActive) return;
        var player = other.GetComponent<HunterPlayer>() ?? other.GetComponentInParent<HunterPlayer>();
        if (player != null)
        {
            player.TakeDamage(spikeDamage);
        }
    }
}
