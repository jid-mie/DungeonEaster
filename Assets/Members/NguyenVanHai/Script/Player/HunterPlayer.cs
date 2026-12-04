using System;
using System.Collections;
using System.Collections.Generic;
using DungeonEater.Core;
using DungeonEater.Session;
using DungeonEater.Tavern;
using NguyenVanHai.Combat;
using NguyenVanHai.Enemies;
using NguyenVanHai.UI;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// HunterPlayer - Bộ điều khiển nhân vật Thợ săn trong Pha Dungeon Roguelite (Combat Phase).
/// Hiện thực hóa toàn bộ đặc tả trong Dungeon Eater.md (Mục 3.2.1):
/// 1. Điều khiển di chuyển 8 hướng (WASD) chuẩn hóa vector vật lý Rigidbody2D.
/// 2. Điều khiển Animator Blend Tree 4 hướng (MoveX, MoveY, IsMoving).
/// 3. Hệ thống Máu (HP = 100), Thể lực (Stamina = 100, hồi 10/s sau 0.5s nghỉ).
/// 4. Cơ chế Dash né tránh: Phím Space, tiêu hao 20 thể lực, có i-frame bất tử.
/// 5. Hệ thống 2 Vũ khí hoán đổi (Phím Q: Kiếm <-> Cung).
/// 6. Combo Kiếm (Light LMB/J 3-hit, Heavy RMB/K Cleave, Skill E Whirlwind).
/// 7. Bắn Cung (Light Quick Shot, Heavy Charged Shot, Skill E Piercing Arrow).
/// 8. Dùng bình máu (Phím R hồi 20 HP), Phím F Tương tác/Nhặt loot.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class HunterPlayer : MonoBehaviour
{
    /// <summary>
    /// Loại vũ khí của Hunter theo đặc tả Dungeon Eater.md (Đóng gói cục bộ trong HunterPlayer).
    /// </summary>
    public enum WeaponType
    {
        Sword, // Kiếm cận chiến, Combo 3 hit, Cleave, Whirlwind
        Bow    // Cung tầm xa, Quick Shot, Charged Shot, Piercing Arrow
    }

    /// <summary>
    /// Trạng thái hoạt động của Hunter trong Combat (Đóng gói cục bộ trong HunterPlayer).
    /// </summary>
    public enum HunterCombatState
    {
        Normal,
        Attacking,
        ChargingBow,
        Dashing,
        Teleporting,
        Hurt,
        Dead
    }

    [Header("--- Chỉ số Sinh tồn (Vitals) ---")]
    [Tooltip("Máu tối đa (cố định 100 theo đặc tả)")]
    [SerializeField] private float maxHealth = 100f;
    [Tooltip("Thể lực tối đa (cố định 100 theo đặc tả)")]
    [SerializeField] private float maxStamina = 100f;
    [Tooltip("Thể lực tiêu tốn mỗi lần Dash (20 theo đặc tả)")]
    [SerializeField] private float dashStaminaCost = 20f;
    [Tooltip("Tốc độ hồi thể lực (10 điểm/giây theo đặc tả)")]
    [SerializeField] private float staminaRegenRate = 10f;
    [Tooltip("Thời gian chờ trước khi bắt đầu hồi thể lực (0.5 giây theo đặc tả)")]
    [SerializeField] private float staminaRegenDelay = 0.5f;

    [Header("--- Di chuyển (Movement) ---")]
    [Tooltip("Tốc độ chạy cơ bản")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("--- Cơ chế Dash (Phòng thủ / Né đòn) ---")]
    [Tooltip("Tốc độ lướt khi Dash")]
    [SerializeField] private float dashSpeed = 13f;
    [Tooltip("Thời gian lướt của Dash")]
    [SerializeField] private float dashDuration = 0.2f;
    [Tooltip("Thời gian hồi giữa 2 lần Dash")]
    [SerializeField] private float dashCooldown = 0.4f;

    [Header("--- Hệ thống Vũ khí & Tấn công ---")]
    [SerializeField] private WeaponType currentWeapon = WeaponType.Sword;
    [Tooltip("LayerMask của kẻ địch để gây sát thương")]
    [SerializeField] private LayerMask enemyLayer;

    [Header("Kiếm (Sword Combat - Vùng chém bán nguyệt 180 độ)")]
    [SerializeField] private float swordAttackRange = 1.3f;
    [SerializeField] private float swordArcAngle = 180f; // Hình bán nguyệt 180 độ bao quát 4 hướng
    [SerializeField] private float swordLightDamage = 20f;
    [SerializeField] private float swordHeavyDamage = 40f;
    [SerializeField] private float swordSkillDamage = 35f;
    [SerializeField] private float comboResetTime = 0.8f;
    [Tooltip("4 Sprite vệt chém bán nguyệt từ Assets/Sprites/Detailed/VFX_Slash_Arc_0..3")]
    [SerializeField] private Sprite[] slashArcSprites;

    [Header("Cung (Bow Combat & Visual)")]
    [Tooltip("Sprite cây cung trạng thái bình thường (weapon_bow.png)")]
    [SerializeField] private Sprite normalBowSprite;
    [Tooltip("Sprite cây cung khi giương dây / tụ lực (weapon_bow_2.png)")]
    [SerializeField] private Sprite drawnBowSprite;
    [Tooltip("Sprite mũi tên cơ bản (VFX_Arrow_Normal_0.png)")]
    [SerializeField] private Sprite normalArrowSprite;
    [Tooltip("Sprite mũi tên phép xuyên thấu (VFX_Arrow_Magic_0.png)")]
    [SerializeField] private Sprite magicArrowSprite;
    [Tooltip("Prefab mũi tên thường (tùy chọn - nếu bỏ trống sẽ tự tạo runtime từ sprite)")]
    [SerializeField] private GameObject normalArrowPrefab;
    [Tooltip("Prefab mũi tên phép (tùy chọn - nếu bỏ trống sẽ tự tạo runtime từ sprite)")]
    [SerializeField] private GameObject magicArrowPrefab;
    [Tooltip("Transform điểm bắn tên (tự tính theo hướng chuột nếu bỏ trống)")]
    [SerializeField] private Transform firePoint;
    [Tooltip("Transform cây cung trên tay Player (tự sinh GameObject BowVisual nếu bỏ trống)")]
    [SerializeField] private Transform bowHolder;
    [SerializeField] private float arrowSpeed = 14f;
    [SerializeField] private float maxChargeTime = 1.2f;

    [Header("--- Bình máu (Potions) ---")]
    [Tooltip("Số lượng lọ máu mang theo")]
    [SerializeField] private int potionCount = 3;
    [Tooltip("Lượng máu hồi phục mỗi lọ (20 HP theo đặc tả)")]
    [SerializeField] private float potionHealAmount = 20f;

    [Header("--- Tương tác (Interact / Pickup) ---")]
    [SerializeField] private float interactionDistance = 0.7f;
    [SerializeField] private float interactionRadius = 0.4f;
    [SerializeField] private LayerMask interactableLayer;

    [Header("--- Animator Parameter Names ---")]
    [SerializeField] private string moveXParam = "MoveX";
    [SerializeField] private string moveYParam = "MoveY";
    [SerializeField] private string isMovingParam = "IsMoving";
    [SerializeField] private string attackTrigger = "Attack";
    [SerializeField] private string isAttackParam = "IsAttack";
    [SerializeField] private string dashTrigger = "Dash";
    [SerializeField] private string teleportTrigger = "Teleport";
    [SerializeField] private string weaponTypeParam = "WeaponType"; // 0: Sword, 1: Bow
    [SerializeField] private Sprite defaultArrowSprite;

    // Runtime States
    private float currentHealth;
    private float currentStamina;
    private float staminaRegenTimer;
    private float dashCooldownTimer;
    private bool isInvulnerable; // i-frame bất tử
    private HunterCombatState combatState = HunterCombatState.Normal;

    // Movement & Facing
    private Vector2 moveInput;
    private Vector2 lastFacingDirection = Vector2.down;
    private Vector2 animationFacing = Vector2.down;
    private Vector2 dashDirection;

    // Combo system
    private int comboIndex = 0;
    private float comboTimer = 0f;

    // Bow charging
    private float currentChargeTime = 0f;
    private float bowReleaseEndTime;
    private float bowReleaseStartTime;
    private Vector2 shotDirection = Vector2.down;
    private DungeonInventoryUI inventoryUI;
    private Transform dungeonCamera;
    private Vector3 cameraRestPosition;
    private float shakeEndTime;
    private float shakeDuration;
    private float shakeStrength;
    private readonly HashSet<EnemyBase> meleeTargets = new HashSet<EnemyBase>();

    // Component references
    private Rigidbody2D rb;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private SpriteRenderer bowSpriteRenderer;

    // Hashes
    private int hashMoveX;
    private int hashMoveY;
    private int hashIsMoving;
    private int hashAttack;
    private int hashIsAttack;
    private int hashDash;
    private int hashTeleport;
    private int hashWeaponType;
    private int hashIsChargingBow;

    private bool hasParamMoveX;
    private bool hasParamMoveY;
    private bool hasParamIsMoving;
    private bool hasParamAttack;
    private bool hasParamIsAttack;
    private bool hasParamDash;
    private bool hasParamTeleport;
    private bool hasParamWeaponType;
    private bool hasParamIsChargingBow;

    private float poisonMarshTimer = 0f;
    private float slowTimer = 0f;
    private float originalMoveSpeed;

    // Events phục vụ UI (HUD Máu, Thể lực, Vũ khí, Bình máu)
    public event Action<float, float> OnHealthChanged;
    public event Action<float, float> OnStaminaChanged;
    public event Action<WeaponType> OnWeaponSwapped;
    public event Action<int> OnPotionCountChanged;

    // Public properties
    public float CurrentHealth => currentHealth;
    public float CurrentStamina => currentStamina;
    public WeaponType CurrentWeapon => currentWeapon;
    public int PotionCount => FindObjectOfType<NguyenVanHai.UI.DungeonInventoryUI>()?.PotionCount ?? potionCount;
    public bool IsInvulnerable => isInvulnerable;
    public Vector2 FacingDirection => lastFacingDirection;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

        LoadStatsFromJson();

        currentHealth = maxHealth;
        currentStamina = maxStamina;
        originalMoveSpeed = moveSpeed;

        InitializeAnimatorHashes();
        if (hasParamWeaponType) animator.SetInteger(hashWeaponType, (int)currentWeapon);
        InitializeBowVisual();
    }

    private void LoadStatsFromJson()
    {
        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        if (cfg == null) return;

        maxHealth = cfg.maxHealth;
        maxStamina = cfg.maxStamina;
        dashStaminaCost = cfg.dashStaminaCost;
        staminaRegenRate = cfg.staminaRegenRate;
        staminaRegenDelay = cfg.staminaRegenDelay;

        moveSpeed = cfg.moveSpeed;
        dashSpeed = cfg.dashSpeed;
        dashDuration = cfg.dashDuration;
        dashCooldown = cfg.dashCooldown;

        swordAttackRange = cfg.swordAttackRange;
        swordArcAngle = cfg.swordArcAngle;
        swordLightDamage = cfg.swordLightDamage;
        swordHeavyDamage = cfg.swordHeavyDamage;
        swordSkillDamage = cfg.swordSkillDamage;
        comboResetTime = cfg.comboResetTime;

        arrowSpeed = cfg.arrowSpeed;
        maxChargeTime = cfg.maxChargeTime;

        potionCount = cfg.potionCount;
        potionHealAmount = cfg.potionHealAmount;
        interactionDistance = cfg.interactionDistance;
        interactionRadius = cfg.interactionRadius;
    }

    private void Start()
    {
        inventoryUI = FindObjectOfType<DungeonInventoryUI>();
        var camera = Camera.main;
        if (camera != null && camera.transform.parent == transform)
        {
            dungeonCamera = camera.transform;
            cameraRestPosition = dungeonCamera.localPosition;
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        OnWeaponSwapped?.Invoke(currentWeapon);
        NotifyPotionInventoryChanged(PotionCount);

        UpdateAnimator(false);
    }

    private void Update()
    {
        if (combatState == HunterCombatState.Dead) return;

        HandleTimers();
        HandleInput();
        UpdateBowVisual();
    }

    private void LateUpdate()
    {
        if (dungeonCamera == null || dungeonCamera.parent != transform) return;

        float remaining = shakeEndTime - Time.time;
        float intensity = Mathf.Clamp01(GameSettingsMenuUI.CurrentSettings.screenShake);
        if (remaining > 0f && intensity > 0f && Time.timeScale > 0f)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * (shakeStrength * intensity * remaining / shakeDuration);
            dungeonCamera.localPosition = cameraRestPosition + (Vector3)offset;
        }
        else if (dungeonCamera.localPosition != cameraRestPosition)
        {
            dungeonCamera.localPosition = cameraRestPosition;
        }
    }

    private void OnDisable()
    {
        if (dungeonCamera != null && dungeonCamera.parent == transform)
            dungeonCamera.localPosition = cameraRestPosition;
    }

    private void FixedUpdate()
    {
        if (combatState == HunterCombatState.Dead)
        {
            rb.velocity = Vector2.zero;
            return;
        }

        if (slowTimer > 0f)
        {
            slowTimer -= Time.fixedDeltaTime;
            if (slowTimer <= 0f) moveSpeed = originalMoveSpeed;
        }

        if (combatState == HunterCombatState.Dashing)
        {
            rb.velocity = dashDirection * dashSpeed;
        }
        else if (combatState == HunterCombatState.Normal)
        {
            rb.velocity = moveInput * moveSpeed;
        }
        else
        {
            // Trong lúc ra đòn hoặc tụ lực, giảm/khóa di chuyển
            rb.velocity = Vector2.zero;
        }
    }

    #region Input & State Handling

    private void HandleInput()
    {
        if (combatState == HunterCombatState.Teleporting)
        {
            moveInput = Vector2.zero;
            UpdateAnimator(false);
            return;
        }

        bool modalOpen = (GameSettingsMenuUI.Instance != null && GameSettingsMenuUI.Instance.IsOpen)
            || (inventoryUI != null && inventoryUI.IsOpen)
            || Time.timeScale <= 0f;
        if (modalOpen)
        {
            moveInput = Vector2.zero;
            if (combatState == HunterCombatState.ChargingBow)
            {
                currentChargeTime = 0f;
                combatState = HunterCombatState.Normal;
            }
            UpdateAnimator(false);
            return;
        }

        // 1. Nhận input di chuyển
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        moveInput = new Vector2(h, v);

        if (moveInput.sqrMagnitude > 1f)
        {
            moveInput.Normalize();
        }

        if (moveInput.sqrMagnitude > 0.01f && combatState == HunterCombatState.Normal)
        {
            lastFacingDirection = moveInput.normalized;
        }

        // 2. Dash (Phím Space)
        if (Input.GetKeyDown(KeyCode.Space))
        {
            TryDash();
        }

        // 3. Đổi vũ khí (Phím Q)
        if (Input.GetKeyDown(KeyCode.Q) && combatState == HunterCombatState.Normal)
        {
            SwapWeapon();
        }

        if (Input.GetKeyDown(KeyCode.Tab) && combatState == HunterCombatState.Normal)
        {
            FindObjectOfType<NguyenVanHai.UI.DungeonInventoryUI>()?.SelectNextQuickItem();
        }

        // 4. Dùng vật phẩm đã chọn (Phím R)
        if (Input.GetKeyDown(KeyCode.R) && combatState == HunterCombatState.Normal)
        {
            UseHealthPotion();
        }

        // 5. Tương tác / Nhặt đồ (Phím F)
        if (Input.GetKeyDown(KeyCode.F))
        {
            TryInteract();
        }

        // 6. Tấn công (Combat Inputs)
        HandleCombatActions();

        if (combatState == HunterCombatState.ChargingBow
            || (combatState == HunterCombatState.Normal && currentWeapon == WeaponType.Bow && moveInput.sqrMagnitude <= 0.01f))
        {
            lastFacingDirection = GetMouseAimDirection(GetBowOrigin());
        }

        UpdateAnimator(moveInput.sqrMagnitude > 0.01f && combatState == HunterCombatState.Normal);
    }

    private void HandleCombatActions()
    {
        if (combatState != HunterCombatState.Normal && combatState != HunterCombatState.ChargingBow) return;

        bool pointerOnUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool heavyHeld = Input.GetMouseButton(1) || Input.GetKey(KeyCode.K);
        if (combatState == HunterCombatState.ChargingBow)
        {
            if (heavyHeld)
                currentChargeTime = Mathf.Min(currentChargeTime + Time.deltaTime, maxChargeTime);
            else
            {
                PerformBowChargedShot(currentChargeTime);
                currentChargeTime = 0f;
            }
            return;
        }

        bool lightClick = !pointerOnUI && Input.GetMouseButtonDown(0);
        if (lightClick || Input.GetKeyDown(KeyCode.J))
        {
            if (currentWeapon == WeaponType.Sword)
            {
                if (lightClick) lastFacingDirection = GetMouseAimDirection(transform.position);
                PerformSwordLightAttack();
            }
            else
            {
                PerformBowQuickShot();
            }
            return;
        }

        if (currentWeapon == WeaponType.Sword)
        {
            bool heavyClick = !pointerOnUI && Input.GetMouseButtonDown(1);
            if (heavyClick || Input.GetKeyDown(KeyCode.K))
            {
                if (heavyClick) lastFacingDirection = GetMouseAimDirection(transform.position);
                PerformSwordCleave();
                return;
            }
        }
        else if ((!pointerOnUI && Input.GetMouseButtonDown(1)) || Input.GetKeyDown(KeyCode.K))
        {
            combatState = HunterCombatState.ChargingBow;
            currentChargeTime = 0f;
            return;
        }

        // Weapon Skill (Phím E)
        if (Input.GetKeyDown(KeyCode.E))
        {
            PerformWeaponSkill();
        }
    }

    #endregion

    #region Dash & Stamina System

    private void TryDash()
    {
        if (dashCooldownTimer > 0f) return;
        if (currentStamina < dashStaminaCost) return;
        if (combatState != HunterCombatState.Normal) return;

        // Tiêu hao thể lực
        currentStamina -= dashStaminaCost;
        staminaRegenTimer = staminaRegenDelay; // Reset thời gian chờ hồi thể lực
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);

        // Hướng Dash: theo hướng đang di chuyển, nếu đứng yên thì theo hướng đang nhìn
        dashDirection = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : lastFacingDirection;

        StartCoroutine(DashRoutine());
    }

    private IEnumerator DashRoutine()
    {
        combatState = HunterCombatState.Dashing;
        isInvulnerable = true; // Kích hoạt i-frame bất tử né đòn
        dashCooldownTimer = dashCooldown;
        SoundManager.Instance?.PlayDash();

        if (hasParamDash)
        {
            animator.SetTrigger(hashDash);
        }

        yield return new WaitForSeconds(dashDuration);

        isInvulnerable = false;
        combatState = HunterCombatState.Normal;
    }

    private void HandleTimers()
    {
        // Dash cooldown
        if (dashCooldownTimer > 0f)
        {
            dashCooldownTimer -= Time.deltaTime;
        }

        // Combo reset timer
        if (comboTimer > 0f)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                comboIndex = 0;
            }
        }

        // Hồi phục thể lực (10 điểm/giây sau 0.5s không tiêu hao)
        if (staminaRegenTimer > 0f)
        {
            staminaRegenTimer -= Time.deltaTime;
        }
        else if (currentStamina < maxStamina)
        {
            currentStamina += staminaRegenRate * Time.deltaTime;
            currentStamina = Mathf.Min(currentStamina, maxStamina);
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }
    }

    #endregion

    #region Combat Mechanics (Kiếm & Cung)

    private void SwapWeapon()
    {
        currentWeapon = (currentWeapon == WeaponType.Sword) ? WeaponType.Bow : WeaponType.Sword;
        comboIndex = 0;
        currentChargeTime = 0f;

        if (hasParamWeaponType)
        {
            animator.SetInteger(hashWeaponType, (int)currentWeapon);
        }

        UpdateBowVisual();
        OnWeaponSwapped?.Invoke(currentWeapon);
    }

    // --- KIẾM ---
    private void PerformSwordLightAttack()
    {
        comboIndex = (comboIndex % 3) + 1; // 1, 2, 3
        comboTimer = comboResetTime;

        var stats = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        float damage = swordLightDamage + (comboIndex - 1) * (stats?.swordComboBonusPerHit ?? 5f);
        var weapon = GameSessionManager.Instance?.GetWeaponStats(true);
        if (weapon != null)
            damage = Mathf.Lerp(weapon.lightDamage, weapon.lightComboFinisherDamage, (comboIndex - 1) * 0.5f);
        StartCoroutine(SwordStrike(swordAttackRange, damage, swordArcAngle, 0.25f, comboIndex));
    }

    private void PerformSwordCleave()
    {
        var stats = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        StartCoroutine(SwordStrike(swordAttackRange * (stats?.swordHeavyRangeMultiplier ?? 1.35f),
            GameSessionManager.Instance?.GetWeaponStats(true)?.heavyDamage ?? swordHeavyDamage, stats?.swordHeavyArcAngle ?? 200f, 0.45f));
    }

    private void PerformSwordSkillWhirlwind()
    {
        var stats = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        StartCoroutine(SwordStrike(swordAttackRange * (stats?.swordSkillRangeMultiplier ?? 1.5f),
            GameSessionManager.Instance?.GetWeaponStats(true)?.skillDamage ?? swordSkillDamage, 360f, 0.5f));
    }

    private IEnumerator SwordStrike(float range, float damage, float arcAngle, float duration, int comboStep = 0)
    {
        const float contactTime = 4f / 60f;
        combatState = HunterCombatState.Attacking;
        Vector2 facing = lastFacingDirection;
        UpdateAnimator(false);
        TriggerAttackAnimation();

        yield return new WaitForSeconds(contactTime);
        if (combatState != HunterCombatState.Attacking) yield break;

        bool heavy = comboStep == 0;
        if (heavy) SoundManager.Instance?.PlaySwordHeavy();
        else SoundManager.Instance?.PlaySwordSlash();

        Color tint = heavy ? new Color(1f, 0.73f, 0.28f, 0.22f) : new Color(0.32f, 0.76f, 1f, 0.18f);
        if (arcAngle >= 360f)
            BossTelegraphVFX.SpawnCircle(transform.position, range, 0.22f, new Color(0.36f, 0.88f, 1f, 0.26f));
        else
            BossTelegraphVFX.SpawnSemiCircle(transform.position, facing, range, arcAngle, 0.15f, tint);
        SpawnSlashVFX(facing, range, arcAngle >= 360f, heavy, comboStep);

        if (DealMeleeDamage(facing, range, damage, arcAngle))
            ShakeCamera(heavy ? 0.16f : 0.08f, heavy ? 0.12f : 0.04f);

        yield return new WaitForSeconds(duration - contactTime);
        EndAttack();
    }

    // --- CUNG ---
    private Vector2 GetMouseAimDirection(Vector2 origin)
    {
        var camera = Camera.main;
        if (camera != null)
        {
            Vector3 mouseScreen = Input.mousePosition;
            mouseScreen.z = transform.position.z - camera.transform.position.z;
            Vector3 mouseWorld = camera.ScreenToWorldPoint(mouseScreen);
            if (camera.transform == dungeonCamera && dungeonCamera.parent == transform)
                mouseWorld -= transform.TransformVector(dungeonCamera.localPosition - cameraRestPosition);
            Vector2 dir = ((Vector2)mouseWorld - origin).normalized;
            if (dir.sqrMagnitude > 0.001f) return dir;
        }
        return lastFacingDirection != Vector2.zero ? lastFacingDirection : Vector2.down;
    }

    private void PerformBowQuickShot()
    {
        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        float quickDmg = GameSessionManager.Instance?.GetWeaponStats(false)?.lightDamage ?? cfg?.bowQuickDamage ?? 15f;

        FireBow(arrowSpeed, quickDmg, false, false, 0.3f);
    }

    private void PerformBowChargedShot(float chargeTime)
    {
        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        var weapon = GameSessionManager.Instance?.GetWeaponStats(false);
        float minChargeDmg = weapon?.heavyMinDamage ?? cfg?.bowChargeMinDamage ?? 20f;
        float maxChargeDmg = weapon?.heavyDamage ?? cfg?.bowChargeMaxDamage ?? 50f;

        float chargeRatio = Mathf.Clamp01(chargeTime / Mathf.Max(0.01f, maxChargeTime));
        float damage = Mathf.Lerp(minChargeDmg, maxChargeDmg, chargeRatio);
        float speed = Mathf.Lerp(arrowSpeed, arrowSpeed * 1.5f, chargeRatio);

        FireBow(speed, damage, chargeRatio >= 0.8f, false, 0.35f);
    }

    private void PerformBowSkillPiercingArrow()
    {
        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        float skillDmg = GameSessionManager.Instance?.GetWeaponStats(false)?.skillDamage ?? cfg?.bowSkillDamage ?? 40f;

        // Mũi tên phép xuyên thấu
        FireBow(arrowSpeed * 1.4f, skillDmg, true, true, 0.4f);
    }

    private void FireBow(float speed, float damage, bool piercing, bool magic, float recovery)
    {
        Vector2 origin = GetBowOrigin();
        shotDirection = ResolveBowAim(origin, GetMouseAimDirection(origin), speed);
        lastFacingDirection = shotDirection;
        combatState = HunterCombatState.Attacking;
        bowReleaseStartTime = Time.time;
        bowReleaseEndTime = Time.time + 0.22f;
        UpdateAnimator(false);
        TriggerAttackAnimation();
        SoundManager.Instance?.PlayBowShoot();
        SpawnArrow(origin, shotDirection, speed, damage, piercing, magic);
        StartCoroutine(ResetAttackState(recovery));
    }

    private Vector2 ResolveBowAim(Vector2 origin, Vector2 aim, float speed)
    {
        if (!GameSettingsMenuUI.CurrentSettings.aimAssist || enemyLayer.value == 0) return aim;

        const float maxAimAngle = 10f;
        float nearestDistance = Mathf.Min(9f, speed * 3f);
        Vector2 bestDirection = aim;
        foreach (var collider in Physics2D.OverlapCircleAll(origin, nearestDistance, enemyLayer))
        {
            var enemy = collider.GetComponentInParent<EnemyBase>();
            if (enemy == null || !enemy.IsAlive) continue;

            Vector2 offset = (Vector2)collider.bounds.center - origin;
            float distance = offset.magnitude;
            if (distance <= 0.01f || distance >= nearestDistance || Vector2.Angle(aim, offset) > maxAimAngle)
                continue;
            if (ArrowProjectile.HasBarrierBetween(origin, origin + offset)) continue;

            bestDirection = offset / distance;
            nearestDistance = distance;
        }

        return bestDirection;
    }

    private void PerformWeaponSkill()
    {
        if (currentWeapon == WeaponType.Sword)
        {
            PerformSwordSkillWhirlwind();
        }
        else
        {
            PerformBowSkillPiercingArrow();
        }
    }

    private bool DealMeleeDamage(Vector2 facing, float range, float damage, float arcAngle)
    {
        Vector2 origin = transform.position;
        meleeTargets.Clear();
        Collider2D[] hits = enemyLayer.value != 0 
            ? Physics2D.OverlapCircleAll(origin, range, enemyLayer)
            : Physics2D.OverlapCircleAll(origin, range);

        foreach (var hit in hits)
        {
            var enemy = hit.GetComponentInParent<EnemyBase>();
            if (enemy == null || !enemy.IsAlive || meleeTargets.Contains(enemy)) continue;

            Vector2 targetPosition = hit.ClosestPoint(origin);
            Vector2 toTarget = targetPosition - origin;
            if (toTarget.sqrMagnitude <= 0.0001f)
                toTarget = (Vector2)hit.bounds.center - origin;
            if (Vector2.Angle(facing, toTarget) > arcAngle * 0.5f) continue;
            if (ArrowProjectile.HasBarrierBetween(origin, targetPosition)) continue;

            meleeTargets.Add(enemy);
            ApplyCombatHit(enemy, damage, toTarget.normalized * 2.5f);
        }
        return meleeTargets.Count > 0;
    }

    private void SpawnSlashVFX(Vector2 facing, float range, bool spin, bool heavy, int comboStep)
    {
        if (slashArcSprites == null || slashArcSprites.Length == 0) return;

        var vfxGo = new GameObject("SlashArc_VFX");
        float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
        vfxGo.transform.position = transform.position + (spin ? Vector3.zero : (Vector3)(facing * (range * 0.26f)));
        if (spin) vfxGo.name = "Whirlwind_VFX";

        var sr = vfxGo.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Projectiles_VFX";
        sr.sortingOrder = 6000;

        sr.color = spin ? new Color(0.65f, 0.9f, 1f, 0.9f)
            : heavy ? new Color(1f, 0.78f, 0.5f, 0.95f) : Color.white;
        sr.flipY = comboStep == 2;

        Destroy(vfxGo, spin ? 0.3f : 0.2f);
        StartCoroutine(PlaySlashVfxRoutine(vfxGo, sr, angle, range, spin));
    }

    private IEnumerator PlaySlashVfxRoutine(GameObject vfxGo, SpriteRenderer sr, float angle, float range, bool spin)
    {
        float frameDuration = spin ? 0.06f : 0.035f;
        for (int i = 0; i < slashArcSprites.Length; i++)
        {
            if (vfxGo == null) yield break;
            sr.sprite = slashArcSprites[i];
            if (sr.sprite != null)
            {
                float spriteDiameter = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
                float diameter = spin ? range * 2f : range * 1.35f;
                vfxGo.transform.localScale = Vector3.one * (diameter / Mathf.Max(0.01f, spriteDiameter));
                float frameRotation = i == 0 ? 135f : i == 1 ? 145f : 0f;
                if (sr.flipY) frameRotation = -frameRotation;
                vfxGo.transform.rotation = Quaternion.Euler(0f, 0f, angle + frameRotation + (spin ? i * 90f : 0f));
            }
            yield return new WaitForSeconds(frameDuration);
        }
        if (vfxGo != null) Destroy(vfxGo);
    }

    public static void ApplyCombatHit(EnemyBase enemy, float damage, Vector2 knockback)
    {
        enemy.TakeDamage(damage, knockback);
        SoundManager.Instance?.PlayHit();
        if (GameSettingsMenuUI.CurrentSettings.showDamageNumbers)
            FloatingText.Spawn(enemy.transform.position + Vector3.up * 0.7f,
                Mathf.RoundToInt(damage).ToString(), new Color(1f, 0.88f, 0.4f));
    }

    private Vector2 GetBowOrigin()
    {
        return (Vector2)transform.position + Vector2.up * 0.52f;
    }

    private void SpawnArrow(Vector2 origin, Vector2 direction, float speed, float damage, bool isPiercing, bool isMagic)
    {
        Vector2 muzzle = firePoint != null ? (Vector2)firePoint.position : origin + direction * 0.35f;
        Vector2 spawnPos = ArrowProjectile.HasBarrierBetween(origin, muzzle) ? origin : muzzle;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Quaternion rot = Quaternion.Euler(0, 0, angle);

        // Fallback nạp prefab từ Resources nếu chưa gán ở Inspector
        if (isMagic && magicArrowPrefab == null && magicArrowSprite == null)
        {
            magicArrowPrefab = Resources.Load<GameObject>("VFX/Projectile_MagicArrow");
        }
        if (!isMagic && normalArrowPrefab == null && normalArrowSprite == null)
        {
            normalArrowPrefab = Resources.Load<GameObject>("VFX/Projectile_Arrow");
        }

        GameObject arrowObj = null;
        if (isMagic && magicArrowPrefab != null)
        {
            arrowObj = Instantiate(magicArrowPrefab, spawnPos, rot);
        }
        else if (!isMagic && normalArrowPrefab != null)
        {
            arrowObj = Instantiate(normalArrowPrefab, spawnPos, rot);
        }
        else
        {
            // Tự động sinh mũi tên runtime nếu chưa gán prefab
            arrowObj = new GameObject(isMagic ? "MagicArrowProjectile" : "ArrowProjectile");
            arrowObj.transform.position = spawnPos;
            arrowObj.transform.rotation = rot;

            var sr = arrowObj.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Projectiles_VFX";
            sr.sortingOrder = 6000;

            sr.sprite = (isMagic ? magicArrowSprite : normalArrowSprite) ?? defaultArrowSprite;
            if (isPiercing && !isMagic) sr.color = new Color(1f, 0.83f, 0.5f);

            var col = arrowObj.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.55f, 0.16f);
        }

        var arrowProj = arrowObj.GetComponent<ArrowProjectile>();
        if (arrowProj == null) arrowProj = arrowObj.AddComponent<ArrowProjectile>();
        arrowProj.Initialize(direction, damage, speed, isPiercing);
    }

    private IEnumerator ResetAttackState(float duration)
    {
        yield return new WaitForSeconds(duration);
        EndAttack();
    }

    private void EndAttack()
    {
        if (combatState == HunterCombatState.Attacking)
            combatState = HunterCombatState.Normal;
        if (animator != null && hasParamIsAttack) animator.SetBool(hashIsAttack, false);
    }

    private void ShakeCamera(float duration, float strength)
    {
        shakeDuration = duration;
        shakeStrength = strength;
        shakeEndTime = Time.time + duration;
    }

    #endregion

    #region Bow Visual & Aiming System

    private void InitializeBowVisual()
    {
        if (bowHolder == null)
        {
            Transform existing = transform.Find("Bow") ?? transform.Find("BowHolder") ?? transform.Find("BowVisual");
            if (existing != null)
            {
                bowHolder = existing;
            }
            else
            {
                GameObject bowGo = new GameObject("BowVisual");
                bowGo.transform.SetParent(transform, false);
                bowHolder = bowGo.transform;
            }
        }

        bowSpriteRenderer = bowHolder.GetComponent<SpriteRenderer>();
        if (bowSpriteRenderer == null)
        {
            bowSpriteRenderer = bowHolder.gameObject.AddComponent<SpriteRenderer>();
        }

        bowSpriteRenderer.sortingLayerName = "Entities";
        bowSpriteRenderer.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 5000) + 10;

        if (normalBowSprite != null)
        {
            bowSpriteRenderer.sprite = normalBowSprite;
            bowHolder.localScale = Vector3.one * (0.57f / normalBowSprite.bounds.size.y);
        }

        UpdateBowVisual();
    }

    private void UpdateBowVisual()
    {
        if (bowHolder == null) return;

        // The draw and release clips already include the bow in the character sprite.
        bool isBowActive = currentWeapon == WeaponType.Bow
            && combatState != HunterCombatState.Dead
            && combatState != HunterCombatState.ChargingBow
            && Time.time >= bowReleaseEndTime;
        if (bowHolder.gameObject.activeSelf != isBowActive)
        {
            bowHolder.gameObject.SetActive(isBowActive);
        }

        if (!isBowActive) return;

        bool charging = combatState == HunterCombatState.ChargingBow;
        bool releasing = Time.time < bowReleaseEndTime;
        float releaseProgress = releasing
            ? Mathf.Clamp01((Time.time - bowReleaseStartTime) / 0.22f)
            : 1f;
        if (bowSpriteRenderer != null)
        {
            if ((charging || releasing) && drawnBowSprite != null)
                bowSpriteRenderer.sprite = drawnBowSprite;
            else if (normalBowSprite != null)
                bowSpriteRenderer.sprite = normalBowSprite;
            float ratio = charging ? Mathf.Clamp01(currentChargeTime / Mathf.Max(0.01f, maxChargeTime)) : 0f;
            bowSpriteRenderer.color = charging
                ? Color.Lerp(Color.white, new Color(1f, 0.78f, 0.35f), ratio)
                : releasing ? Color.Lerp(new Color(1f, 1f, 0.55f), Color.white, releaseProgress) : Color.white;
        }

        Vector2 origin = GetBowOrigin();
        Vector2 aimDir = combatState == HunterCombatState.Attacking ? shotDirection : GetMouseAimDirection(origin);
        float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;

        float recoil = releasing ? 0.18f * (1f - releaseProgress) : 0f;
        Vector2 bowPosition = origin + aimDir * (0.35f - recoil);
        bowHolder.SetPositionAndRotation(new Vector3(bowPosition.x, bowPosition.y, transform.position.z),
            Quaternion.Euler(0f, 0f, angle));

        if (bowSpriteRenderer != null && spriteRenderer != null)
            bowSpriteRenderer.sortingOrder = spriteRenderer.sortingOrder + (aimDir.y > 0.45f ? -1 : 1);
    }

    #endregion

    #region Health, Potions & Damage Taking

    /// <summary>
    /// Nhận sát thương từ quái vật hoặc bẫy trong dungeon.
    /// </summary>
    public void TakeDamage(float damage, Vector2 knockbackDirection = default)
    {
        if (isInvulnerable || combatState == HunterCombatState.Dead) return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(0, currentHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        ShakeCamera(0.13f, 0.10f);

        if (currentHealth <= 0)
        {
            Die();
        }
        else
        {
            StartCoroutine(DamageFeedbackRoutine(knockbackDirection));
        }
    }

    private IEnumerator DamageFeedbackRoutine(Vector2 knockbackDir)
    {
        isInvulnerable = true;

        // Flash màu đỏ báo hiệu trúng đòn (Hit feedback)
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.red;
        }

        // Knockback nhẹ
        if (knockbackDir != Vector2.zero)
        {
            rb.velocity = knockbackDir.normalized * 4f;
        }

        yield return new WaitForSeconds(0.12f);

        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.white;
        }

        // i-frame nhấp nháy bảo vệ ngắn sau khi nhận đòn
        for (int i = 0; i < 3; i++)
        {
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            yield return new WaitForSeconds(0.08f);
            if (spriteRenderer != null) spriteRenderer.enabled = true;
            yield return new WaitForSeconds(0.08f);
        }

        isInvulnerable = false;
    }

    /// <summary>
    /// Hiệu ứng dẫm đầm lầy độc (TaiLieu.md mục 5.2): Trừ máu mỗi 2s và làm chậm x2 lần.
    /// </summary>
    public void ApplyPoisonMarsh(float dmgPerTick, float interval, float slowMultiplier)
    {
        moveSpeed = originalMoveSpeed * slowMultiplier;
        slowTimer = 0.5f;

        poisonMarshTimer += Time.deltaTime;
        if (poisonMarshTimer >= interval)
        {
            poisonMarshTimer = 0f;
            TakeDamage(dmgPerTick);
        }
    }

    /// <summary>
    /// Sử dụng bình máu (Phím R): Hồi 20 HP theo đặc tả.
    /// </summary>
    public void UseHealthPotion()
    {
        var inventory = FindObjectOfType<NguyenVanHai.UI.DungeonInventoryUI>();
        if (inventory != null)
        {
            inventory.UseSelectedQuickItem();
            return;
        }
        if (potionCount <= 0 || !TryUseInventoryItem("health_potion")) return;

        potionCount--;
        NotifyPotionInventoryChanged(potionCount);
    }

    public void NotifyPotionInventoryChanged(int count) => OnPotionCountChanged?.Invoke(count);

    public bool TryUseInventoryItem(string itemId)
    {
        if (combatState != HunterCombatState.Normal || Time.timeScale <= 0f) return false;
        if (itemId == "health_potion")
        {
            if (currentHealth >= maxHealth) return false;
            currentHealth = Mathf.Min(maxHealth, currentHealth + potionHealAmount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            combatState = HunterCombatState.Attacking;
            StartCoroutine(ResetAttackState(0.3f));
            return true;
        }
        if (itemId != "grenade_explo" && itemId != "grenade_ice" && itemId != "grenade_poison") return false;

        Vector2 direction = GetMouseAimDirection(transform.position);
        Vector2 origin = transform.position;
        var obstacle = Physics2D.Raycast(origin, direction, 3.5f, LayerMask.GetMask("Obstacle"));
        float distance = obstacle.collider != null ? Mathf.Max(0f, obstacle.distance - 0.2f) : 3.5f;
        Vector2 center = origin + direction * distance;
        if (itemId == "grenade_poison")
        {
            StartCoroutine(PoisonCloud(center));
        }
        else
        {
            bool ice = itemId == "grenade_ice";
            NguyenMinhHiep.Combat.BossAoEIndicator.CreateCircle(center, 2.5f, 0.35f,
                ice ? new Color(0.25f, 0.8f, 1f) : new Color(1f, 0.45f, 0.1f));
            ApplyGrenadeHit(center, 2.5f, ice ? 15f : 50f, ice ? 0f : 3.5f, ice ? 2f : 0f);
        }
        combatState = HunterCombatState.Attacking;
        StartCoroutine(ResetAttackState(0.25f));
        return true;
    }

    private IEnumerator PoisonCloud(Vector2 center)
    {
        for (int tick = 0; tick < 8; tick++)
        {
            NguyenMinhHiep.Combat.BossAoEIndicator.CreateCircle(center, 3f, 0.5f, new Color(0.6f, 0.3f, 0.9f, 0.55f));
            ApplyGrenadeHit(center, 3f, 8f, 0f, 0f, 0.6f);
            yield return new WaitForSeconds(0.5f);
        }
    }

    private void ApplyGrenadeHit(Vector2 center, float radius, float damage, float knockback, float freeze, float movementScale = 1f)
    {
        var hitEnemies = new HashSet<NguyenVanHai.Enemies.EnemyBase>();
        foreach (var hit in Physics2D.OverlapCircleAll(center, radius))
        {
            var enemy = hit.GetComponentInParent<NguyenVanHai.Enemies.EnemyBase>();
            if (enemy == null || !enemy.IsAlive || !hitEnemies.Add(enemy)) continue;
            Vector2 away = (Vector2)enemy.transform.position - center;
            if (Physics2D.Linecast(center, enemy.transform.position, LayerMask.GetMask("Obstacle")).collider != null)
                continue;
            enemy.TakeDamage(damage, away.normalized * knockback);
            if (freeze > 0f) enemy.ApplyGrenadeMovement(0f, freeze);
            else if (movementScale < 1f) enemy.ApplyGrenadeMovement(movementScale, 0.5f);
        }
    }

    private void Die()
    {
        EndAttack();
        combatState = HunterCombatState.Dead;
        rb.velocity = Vector2.zero;
        if (bowHolder != null) bowHolder.gameObject.SetActive(false);

        // Thông báo Game Loop Manager (Mất 50% nguyên liệu, hồi sinh ở cổng dungeon theo đặc tả)
        SendMessage("OnPlayerDied", SendMessageOptions.DontRequireReceiver);
    }

    #endregion

    #region Interaction & Animation Helpers

    private void TryInteract()
    {
        Vector2 checkPos = (Vector2)transform.position + (lastFacingDirection * interactionDistance);
        Collider2D hit = Physics2D.OverlapCircle(checkPos, interactionRadius, interactableLayer);
        if (hit != null)
        {
            IInteractable interactable = hit.GetComponent<IInteractable>();
            if (interactable != null)
            {
                interactable.Interact(null); // Có thể truyền Hunter nếu cần
                return;
            }
            hit.SendMessage("OnInteract", this, SendMessageOptions.DontRequireReceiver);
        }
    }

    private void UpdateAnimator(bool isMoving)
    {
        if (animator == null) return;

        float absX = Mathf.Abs(lastFacingDirection.x);
        float absY = Mathf.Abs(lastFacingDirection.y);
        bool horizontal = absX > absY || (Mathf.Approximately(absX, absY) && animationFacing.x != 0f);
        animationFacing = horizontal ? new Vector2(Mathf.Sign(lastFacingDirection.x), 0f)
            : new Vector2(0f, Mathf.Sign(lastFacingDirection.y));

        if (hasParamMoveX)
        {
            animator.SetFloat(hashMoveX, animationFacing.x);
        }

        if (hasParamMoveY)
        {
            animator.SetFloat(hashMoveY, animationFacing.y);
        }

        if (hasParamIsMoving)
        {
            animator.SetBool(hashIsMoving, isMoving);
        }

        if (hasParamIsChargingBow)
            animator.SetBool(hashIsChargingBow, combatState == HunterCombatState.ChargingBow);

        // Every side-view clip now contains the actual facing; mirroring would make movement look backward.
        if (spriteRenderer != null) spriteRenderer.flipX = false;
    }

    private void TriggerAttackAnimation()
    {
        if (animator == null) return;

        if (hasParamIsAttack)
        {
            animator.SetBool(hashIsAttack, true);
        }
        else if (hasParamAttack)
        {
            animator.SetTrigger(hashAttack);
        }
    }

    public IEnumerator TeleportTo(Vector3 destination, Action atMidpoint = null)
    {
        if (combatState == HunterCombatState.Dead) yield break;
        combatState = HunterCombatState.Teleporting;
        moveInput = Vector2.zero;
        rb.velocity = Vector2.zero;
        UpdateAnimator(false);
        if (animator != null && hasParamTeleport)
            animator.SetTrigger(hashTeleport);

        // Change floors while the sprite is almost transparent, then let it reappear.
        yield return new WaitForSeconds(0.15f);
        if (combatState == HunterCombatState.Dead) yield break;
        atMidpoint?.Invoke();
        rb.position = new Vector2(destination.x, destination.y);
        transform.position = destination;
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(0.2f);
        if (combatState == HunterCombatState.Teleporting)
            combatState = HunterCombatState.Normal;
    }

    private void InitializeAnimatorHashes()
    {
        if (animator == null) return;

        hashMoveX = Animator.StringToHash(moveXParam);
        hashMoveY = Animator.StringToHash(moveYParam);
        hashIsMoving = Animator.StringToHash(isMovingParam);
        hashAttack = Animator.StringToHash(attackTrigger);
        hashIsAttack = Animator.StringToHash(isAttackParam);
        hashDash = Animator.StringToHash(dashTrigger);
        hashTeleport = Animator.StringToHash(teleportTrigger);
        hashWeaponType = Animator.StringToHash(weaponTypeParam);
        hashIsChargingBow = Animator.StringToHash("IsChargingBow");

        foreach (var param in animator.parameters)
        {
            if (param.name == moveXParam) hasParamMoveX = true;
            else if (param.name == moveYParam) hasParamMoveY = true;
            else if (param.name == isMovingParam) hasParamIsMoving = true;
            else if (param.name == attackTrigger) hasParamAttack = true;
            else if (param.name == isAttackParam) hasParamIsAttack = true;
            else if (param.name == dashTrigger) hasParamDash = true;
            else if (param.name == teleportTrigger) hasParamTeleport = true;
            else if (param.name == weaponTypeParam) hasParamWeaponType = true;
            else if (param.name == "IsChargingBow") hasParamIsChargingBow = true;
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Vùng tương tác phím F
        Vector2 interactPos = (Vector2)transform.position + (lastFacingDirection * interactionDistance);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(interactPos, interactionRadius);

        // Vùng chém cận chiến hình BÁN NGUYỆT 180 độ theo hướng nhìn
        Vector2 facing = lastFacingDirection != Vector2.zero ? lastFacingDirection : Vector2.down;
        float baseAngle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
        Gizmos.color = Color.red;

        int segments = 16;
        float halfArc = swordArcAngle * 0.5f; // 90 độ mỗi bên = 180 độ bán nguyệt
        Vector3 center = transform.position;
        Vector3 startPoint = center + new Vector3(Mathf.Cos((baseAngle - halfArc) * Mathf.Deg2Rad), Mathf.Sin((baseAngle - halfArc) * Mathf.Deg2Rad), 0f) * swordAttackRange;
        Gizmos.DrawLine(center, startPoint);

        Vector3 prevPoint = startPoint;
        for (int i = 1; i <= segments; i++)
        {
            float currentAngle = baseAngle - halfArc + ((halfArc * 2f) * i / segments);
            Vector3 nextPoint = center + new Vector3(Mathf.Cos(currentAngle * Mathf.Deg2Rad), Mathf.Sin(currentAngle * Mathf.Deg2Rad), 0f) * swordAttackRange;
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }
        Gizmos.DrawLine(center, prevPoint);
    }

    #endregion
}
