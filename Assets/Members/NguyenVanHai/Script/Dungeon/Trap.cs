using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bẫy địa hình trong Dungeon (Dungeon Eater.md mục 5.2):
/// 1. FloorSpikes : Bẫy gai sàn chồi lên theo chu kỳ gây sát thương.
/// 2. PoisonMarsh : Vũng đầm lầy độc — làm chậm x2 lần và trừ máu định kỳ (kể cả khi đứng yên).
/// 3. Lava        : Dung nham / Nham thạch (Tầng 4) — gây sát thương bỏng ngay khi dẫm vào và đốt liên tục khi đứng trên đó.
/// Hỗ trợ gắn trực tiếp lên GameObject (BoxCollider2D) hoặc Tilemap (TilemapCollider2D / CompositeCollider2D).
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

    private bool isSpikeActive = false;
    private Collider2D trapCol;
    private SpriteRenderer sr;
    private readonly Collider2D[] overlapResults = new Collider2D[24];
    private ContactFilter2D contactFilter;

    // Theo dõi timer riêng cho từng Player đang đứng trên Poison / Lava (không bị lỗi Rigidbody Sleep)
    private bool wasPlayerInside = false;
    private float hazardTickTimer = 0f;

    private void Awake()
    {
        trapCol = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        if (trapCol != null) trapCol.isTrigger = true;

        contactFilter = new ContactFilter2D();
        contactFilter.useTriggers = true;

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

    private void Start()
    {
        if (type == TrapType.FloorSpikes)
        {
            StartCoroutine(SpikeCycleRoutine());
        }
    }

    private void Update()
    {
        if (type == TrapType.PoisonMarsh || type == TrapType.Lava)
        {
            UpdateContinuousHazard();
        }
    }

    /// <summary>
    /// Quét trực tiếp OverlapCollider mỗi frame cho PoisonMarsh và Lava.
    /// Hoạt động 100% trên cả BoxCollider2D, TilemapCollider2D, CompositeCollider2D và kể cả khi Player đứng yên (không sợ Rigidbody Sleep).
    /// </summary>
    private void UpdateContinuousHazard()
    {
        if (trapCol == null || !trapCol.enabled) return;

        HunterPlayer player = FindOverlappingPlayer();
        if (player == null)
        {
            wasPlayerInside = false;
            hazardTickTimer = 0f;
            return;
        }

        if (type == TrapType.PoisonMarsh)
        {
            // Làm chậm liên tục khi đứng trong đầm lầy độc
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

    private HunterPlayer FindOverlappingPlayer()
    {
        int count = trapCol.OverlapCollider(contactFilter, overlapResults);
        for (int i = 0; i < count; i++)
        {
            Collider2D col = overlapResults[i];
            if (col == null || col == trapCol) continue;

            var player = col.GetComponent<HunterPlayer>() ?? col.GetComponentInParent<HunterPlayer>();
            if (player != null && player.isActiveAndEnabled)
            {
                return player;
            }
        }
        return null;
    }

    private IEnumerator SpikeCycleRoutine()
    {
        while (true)
        {
            // 1. Trạng thái thụt gai (An toàn)
            isSpikeActive = false;
            if (retractedSprite != null && sr != null) sr.sprite = retractedSprite;
            else if (sr != null) sr.color = new Color(0.7f, 0.7f, 0.7f, 0.6f);

            yield return new WaitForSeconds(spikeCycleTime);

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

    private void DamageAnyoneStandingOnTrap()
    {
        if (trapCol == null || !isSpikeActive) return;

        var player = FindOverlappingPlayer();
        if (player != null)
        {
            player.TakeDamage(spikeDamage);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponent<HunterPlayer>() ?? other.GetComponentInParent<HunterPlayer>();
        if (player == null) return;

        if (type == TrapType.FloorSpikes && isSpikeActive)
        {
            player.TakeDamage(spikeDamage);
        }
    }
}
