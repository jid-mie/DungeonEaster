using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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

    /// <summary>Cutscene mở đầu (TranHuuHau.Prologue): khóa từng vũ khí cho tới khi người chơi nhặt lên. Mặc định mở.</summary>
    public static bool SwordUnlocked = true;
    public static bool BowUnlocked = true;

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
    private Vector3 bowCenterOffset = Vector3.zero;
    private bool hasCustomBowHolder = false;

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
    private int hashWeaponType;
    private int hashIsChargingBow;
    private int hashTeleport;

    private bool hasParamMoveX;
    private bool hasParamMoveY;
    private bool hasParamIsMoving;
    private bool hasParamAttack;
    private bool hasParamIsAttack;
    private bool hasParamDash;
    private bool hasParamWeaponType;
    private bool hasParamIsChargingBow;
    private bool hasParamTeleport;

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
    public int PotionCount => potionCount;
    /// <summary>Đang đứng bình thường (không đánh / lướt / bị thương) → được dùng vật phẩm như ném lựu đạn.</summary>
    public bool CanUseItems => combatState == HunterCombatState.Normal && currentHealth > 0f;

    /// <summary>Đặt số bình máu theo túi đồ trong save (thay vì luôn được 3 bình mỗi lần vào Dungeon).</summary>
    public void SetPotionCount(int count)
    {
        potionCount = Mathf.Max(0, count);
        OnPotionCountChanged?.Invoke(potionCount);
    }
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

        var session = DungeonEater.Session.GameSessionManager.Instance;
        if (session != null)
        {
            currentHealth = Mathf.Clamp(session.Data.currentHealth, 1f, maxHealth);
            session.SetPlayerHealth(currentHealth, maxHealth);

            // Đồng bộ số bình máu hiện có từ Session (New Game = 0)
            int totalPotions = 0;
            if (session.Data.bagSlots != null)
                foreach (var s in session.Data.bagSlots)
                    if (s != null && !s.IsEmpty && string.Equals(s.itemId, "health_potion", StringComparison.OrdinalIgnoreCase)) totalPotions += s.count;
            if (session.Data.quickSlots != null)
                foreach (var s in session.Data.quickSlots)
                    if (s != null && !s.IsEmpty && string.Equals(s.itemId, "health_potion", StringComparison.OrdinalIgnoreCase)) totalPotions += s.count;
            potionCount = totalPotions;
        }
        else
        {
            currentHealth = maxHealth;
        }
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
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        OnWeaponSwapped?.Invoke(currentWeapon);
        OnPotionCountChanged?.Invoke(potionCount);

        UpdateAnimator(Vector2.zero, false);
    }

    private void Update()
    {
        if (combatState == HunterCombatState.Dead) return;

        HandleTimers();
        HandleInput();
        UpdateBowVisual();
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
        if (Input.GetKeyDown(KeyCode.Q) && combatState == HunterCombatState.Normal && SwordUnlocked && BowUnlocked)
        {
            SwapWeapon();
        }

        // 4. Dùng bình máu (Phím R) — khi có hòm đồ Dungeon thì phím R do nó xử lý (dùng ô Quick Item đang chọn: máu hoặc lựu đạn)
        if (Input.GetKeyDown(KeyCode.R) && combatState == HunterCombatState.Normal && !NguyenVanHai.UI.DungeonInventoryUI.HandlesUseKey)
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
            lastFacingDirection = GetMouseAimDirection();

        UpdateAnimator(moveInput, moveInput.sqrMagnitude > 0.01f && combatState == HunterCombatState.Normal);
    }

    private void HandleCombatActions()
    {
        if (combatState != HunterCombatState.Normal && combatState != HunterCombatState.ChargingBow) return;
        // Cutscene mở đầu: chưa nhặt vũ khí nào thì chưa tấn công được
        if (currentWeapon == WeaponType.Sword ? !SwordUnlocked : !BowUnlocked) return;

        // Light Attack: Chuột trái (LMB) hoặc phím J
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J))
        {
            if (currentWeapon == WeaponType.Sword)
            {
                PerformSwordLightAttack();
            }
            else
            {
                PerformBowQuickShot();
            }
        }

        // Heavy Attack: Chuột phải (RMB) hoặc phím K
        if (currentWeapon == WeaponType.Sword)
        {
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.K))
            {
                PerformSwordCleave();
            }
        }
        else if (currentWeapon == WeaponType.Bow)
        {
            // Cung tụ lực (Hold RMB / K)
            if (Input.GetMouseButton(1) || Input.GetKey(KeyCode.K))
            {
                combatState = HunterCombatState.ChargingBow;
                currentChargeTime += Time.deltaTime;
                currentChargeTime = Mathf.Min(currentChargeTime, maxChargeTime);
            }

            if (Input.GetMouseButtonUp(1) || Input.GetKeyUp(KeyCode.K))
            {
                if (combatState == HunterCombatState.ChargingBow)
                {
                    PerformBowChargedShot(currentChargeTime);
                    currentChargeTime = 0f;
                }
            }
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
        DungeonEater.Polish.GameJuice.PlayerDash(transform.position, dashDirection);

        StartCoroutine(DashRoutine());
    }

    private readonly List<Collider2D> dashIgnoredColliders = new List<Collider2D>();

    private IEnumerator DashRoutine()
    {
        combatState = HunterCombatState.Dashing;
        isInvulnerable = true; // Kích hoạt i-frame bất tử miễn nhiễm sát thương
        dashCooldownTimer = dashCooldown;

        // Cho phép lướt xuyên qua toàn bộ Quái / Boss / Đạn quái nhưng vẫn bị chặn bởi Tường & Cửa đóng (không xuyên ra ngoài map)
        SetDashPhaseThroughEnemies(true);

        Color originalColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, 0.55f);
        }

        if (hasParamDash)
        {
            animator.SetTrigger(hashDash);
        }

        yield return new WaitForSeconds(dashDuration);

        SetDashPhaseThroughEnemies(false);
        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
        }

        isInvulnerable = false;
        combatState = HunterCombatState.Normal;
    }

    private void SetDashPhaseThroughEnemies(bool ignore)
    {
        Collider2D[] playerCols = GetComponentsInChildren<Collider2D>(true);

        if (ignore)
        {
            dashIgnoredColliders.Clear();

            var enemies = FindObjectsOfType<NguyenVanHai.Enemies.EnemyBase>();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] == null) continue;
                var cols = enemies[i].GetComponentsInChildren<Collider2D>(true);
                for (int j = 0; j < cols.Length; j++)
                {
                    if (cols[j] != null) dashIgnoredColliders.Add(cols[j]);
                }
            }

            var spores = FindObjectsOfType<NguyenVanHai.Combat.SporeProjectile>();
            for (int i = 0; i < spores.Length; i++)
            {
                if (spores[i] == null) continue;
                var cols = spores[i].GetComponentsInChildren<Collider2D>(true);
                for (int j = 0; j < cols.Length; j++)
                {
                    if (cols[j] != null) dashIgnoredColliders.Add(cols[j]);
                }
            }

            for (int p = 0; p < playerCols.Length; p++)
            {
                if (playerCols[p] == null) continue;
                for (int e = 0; e < dashIgnoredColliders.Count; e++)
                {
                    if (dashIgnoredColliders[e] != null)
                    {
                        Physics2D.IgnoreCollision(playerCols[p], dashIgnoredColliders[e], true);
                    }
                }
            }
        }
        else
        {
            for (int p = 0; p < playerCols.Length; p++)
            {
                if (playerCols[p] == null) continue;
                for (int e = 0; e < dashIgnoredColliders.Count; e++)
                {
                    if (dashIgnoredColliders[e] != null)
                    {
                        Physics2D.IgnoreCollision(playerCols[p], dashIgnoredColliders[e], false);
                    }
                }
            }
            dashIgnoredColliders.Clear();
        }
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
        combatState = HunterCombatState.Attacking;
        comboIndex = (comboIndex % 3) + 1; // 1, 2, 3
        comboTimer = comboResetTime;

        TriggerAttackAnimation();

        // Gây sát thương theo combo hit
        // Nâng cấp Kiếm (Bảng 7.5): nhân hệ số theo cấp hiện tại
        float damage = (swordLightDamage + (comboIndex - 1) * 5f) * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.SwordLightMultiplier;
        DungeonEater.Polish.GameJuice.PlayerSwing(comboIndex == 3);
        DealMeleeDamage(swordAttackRange, damage, swordArcAngle);

        StartCoroutine(ResetAttackState(0.25f));
    }

    private void PerformSwordCleave()
    {
        combatState = HunterCombatState.Attacking;
        TriggerAttackAnimation();

        // Cleave quét hình bán nguyệt rộng hơn, sát thương lớn
        DungeonEater.Polish.GameJuice.PlayerSwing(true);
        DealMeleeDamage(swordAttackRange * 1.35f, swordHeavyDamage * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.SwordHeavyMultiplier, 200f);

        StartCoroutine(ResetAttackState(0.45f));
    }

    private void PerformSwordSkillWhirlwind()
    {
        combatState = HunterCombatState.Attacking;
        TriggerAttackAnimation();

        // Whirlwind quét tròn 360 độ xung quanh người
        DungeonEater.Polish.GameJuice.PlayerSpin();
        Collider2D[] hits = enemyLayer.value != 0 
            ? Physics2D.OverlapCircleAll(transform.position, swordAttackRange * 1.5f, enemyLayer)
            : Physics2D.OverlapCircleAll(transform.position, swordAttackRange * 1.5f);
        foreach (var hit in hits)
        {
            ApplyDamageToTarget(hit, swordSkillDamage * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.SwordSkillMultiplier);
        }

        StartCoroutine(ResetAttackState(0.5f));
    }

    // --- CUNG ---
    private Vector2 GetMouseAimDirection()
    {
        if (Camera.main != null)
        {
            Vector3 mouseScreen = Input.mousePosition;
            mouseScreen.z = Mathf.Abs(Camera.main.transform.position.z);
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(mouseScreen);
            mouseWorld.z = 0f;
            Vector2 dir = ((Vector2)mouseWorld - GetBowMuzzlePosition()).normalized;
            if (dir.sqrMagnitude > 0.001f) return dir;
        }
        return lastFacingDirection != Vector2.zero ? lastFacingDirection : Vector2.down;
    }

    private void PerformBowQuickShot()
    {
        combatState = HunterCombatState.Attacking;
        Vector2 shootDir = GetMouseAimDirection();
        lastFacingDirection = shootDir;
        UpdateAnimator(shootDir, false);
        bowReleaseEndTime = Time.time + 0.22f;
        TriggerAttackAnimation();

        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        float quickDmg = (cfg != null ? cfg.bowQuickDamage : 15f) * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.BowLightMultiplier;

        StartCoroutine(ReleaseArrowAfterPose(shootDir, arrowSpeed, quickDmg, false));
        StartCoroutine(ResetAttackState(0.3f));
    }

    private void PerformBowChargedShot(float chargeTime)
    {
        combatState = HunterCombatState.Attacking;
        Vector2 shootDir = GetMouseAimDirection();
        lastFacingDirection = shootDir;
        UpdateAnimator(shootDir, false);
        bowReleaseEndTime = Time.time + 0.22f;
        TriggerAttackAnimation();

        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        float minChargeDmg = cfg != null ? cfg.bowChargeMinDamage : 20f;
        float maxChargeDmg = cfg != null ? cfg.bowChargeMaxDamage : 50f;

        float chargeRatio = Mathf.Clamp01(chargeTime / maxChargeTime);
        float damage = Mathf.Lerp(minChargeDmg, maxChargeDmg, chargeRatio) * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.BowChargeMultiplier;
        float speed = Mathf.Lerp(arrowSpeed, arrowSpeed * 1.5f, chargeRatio);

        StartCoroutine(ReleaseArrowAfterPose(shootDir, speed, damage, chargeRatio >= 0.8f));
        StartCoroutine(ResetAttackState(0.35f));
    }

    private void PerformBowSkillPiercingArrow()
    {
        combatState = HunterCombatState.Attacking;
        Vector2 shootDir = GetMouseAimDirection();
        lastFacingDirection = shootDir;
        UpdateAnimator(shootDir, false);
        bowReleaseEndTime = Time.time + 0.22f;
        TriggerAttackAnimation();

        var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
        float skillDmg = (cfg != null ? cfg.bowSkillDamage : 40f) * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.BowSkillMultiplier;

        // Mũi tên phép xuyên thấu
        StartCoroutine(ReleaseArrowAfterPose(shootDir, arrowSpeed * 1.4f, skillDmg, true));
        StartCoroutine(ResetAttackState(0.4f));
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

    private void DealMeleeDamage(float range, float damage, float arcAngle = 180f)
    {
        Vector2 facing = lastFacingDirection != Vector2.zero ? lastFacingDirection : Vector2.down;

        // Sinh hiệu ứng vệt chém bán nguyệt VFX nếu có sprite
        SpawnSlashVFX(facing, range);

        Collider2D[] hits = enemyLayer.value != 0 
            ? Physics2D.OverlapCircleAll(transform.position, range, enemyLayer)
            : Physics2D.OverlapCircleAll(transform.position, range);

        foreach (var hit in hits)
        {
            if (hit == null || hit.gameObject == gameObject) continue;

            Vector2 toTarget = (Vector2)hit.transform.position - (Vector2)transform.position;
            // Nếu quái áp sát quá gần đè lên người thì trúng đòn luôn
            if (toTarget.sqrMagnitude < 0.15f)
            {
                ApplyDamageToTarget(hit, damage);
                continue;
            }

            // Kiểm tra góc quét hình bán nguyệt (180 độ theo hướng mặt)
            float angle = Vector2.Angle(facing, toTarget);
            if (angle <= arcAngle * 0.5f)
            {
                ApplyDamageToTarget(hit, damage);
            }
        }
    }

    private void SpawnSlashVFX(Vector2 facing, float range)
    {
        if (slashArcSprites == null || slashArcSprites.Length == 0) return;

        var vfxGo = new GameObject("SlashArc_VFX");
        float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
        vfxGo.transform.position = transform.position + (Vector3)(facing * (range * 0.55f));
        vfxGo.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        var sr = vfxGo.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Projectiles_VFX";
        sr.sortingOrder = 6000;

        StartCoroutine(PlaySlashVfxRoutine(vfxGo, sr));
    }

    private IEnumerator PlaySlashVfxRoutine(GameObject vfxGo, SpriteRenderer sr)
    {
        float frameDuration = 0.035f; // 4 frame x 0.035s = ~0.14s dứt khoát
        for (int i = 0; i < slashArcSprites.Length; i++)
        {
            if (vfxGo == null) yield break;
            sr.sprite = slashArcSprites[i];
            yield return new WaitForSeconds(frameDuration);
        }
        if (vfxGo != null) Destroy(vfxGo);
    }

    public static bool CheatOneHitKillEnabled { get; set; } = false;
    public const float CheatOneHitDamage = 999999f;

    private void ApplyDamageToTarget(Collider2D targetCollider, float damage)
    {
        if (targetCollider == null || targetCollider.gameObject == gameObject) return;
        if (CheatOneHitKillEnabled) damage = CheatOneHitDamage;

        // Gây sát thương trực tiếp cho EnemyBase nếu có
        var enemy = targetCollider.GetComponentInParent<NguyenVanHai.Enemies.EnemyBase>();
        if (enemy != null && enemy.IsAlive)
        {
            Vector2 kb = (targetCollider.transform.position - transform.position).normalized * 2.5f;
            enemy.TakeDamage(damage, kb);
            return;
        }

        targetCollider.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
    }

    private Vector2 GetBowMuzzlePosition()
    {
        if (firePoint != null) return firePoint.position;
        if (hasCustomBowHolder && bowHolder != null) return bowHolder.position;
        if (spriteRenderer == null || spriteRenderer.sprite == null)
            return transform.TransformPoint(new Vector3(0f, 0.52f, 0f));

        Sprite sprite = spriteRenderer.sprite;
        Vector2 bowAnchor;
        // Bow/arrow intersection in each cell of HunterBowDraw_4Dir, measured in sprite UVs.
        // Convert through the sprite pivot and PPU so the muzzle follows player scale as well.
        switch (sprite.name)
        {
            case "HunterBowDraw_Down": bowAnchor = new Vector2(0.65f, 0.57f); break;
            case "HunterBowDraw_Up": bowAnchor = new Vector2(0.70f, 0.63f); break;
            case "HunterBowDraw_Left": bowAnchor = new Vector2(0.26f, 0.59f); break;
            case "HunterBowDraw_Right": bowAnchor = new Vector2(0.72f, 0.59f); break;
            default: return spriteRenderer.bounds.center;
        }
        Vector2 local = (Vector2.Scale(sprite.rect.size, bowAnchor) - sprite.pivot) / sprite.pixelsPerUnit;
        if (spriteRenderer.flipX) local.x = -local.x;
        if (spriteRenderer.flipY) local.y = -local.y;
        return spriteRenderer.transform.TransformPoint(local);
    }

    private IEnumerator ReleaseArrowAfterPose(Vector2 direction, float speed, float damage, bool isPiercing)
    {
        // Lock the aim at the input frame, but spawn from the pose shown at release.
        Vector2 target = GetBowMuzzlePosition() + direction * 100f;
        Camera camera = Camera.main;
        if (camera != null)
        {
            Vector3 mouse = Input.mousePosition;
            mouse.z = Mathf.Abs(camera.transform.position.z - transform.position.z);
            target = camera.ScreenToWorldPoint(mouse);
        }

        // BowShoot holds its drawn pose for two 0.075s frames before returning to idle.
        yield return new WaitForSeconds(0.075f);
        if (combatState != HunterCombatState.Attacking || currentWeapon != WeaponType.Bow)
            yield break;

        Vector3 muzzleLocal = transform.InverseTransformPoint(GetBowMuzzlePosition());
        // At 0.15s the clip removes the drawn arrow; release the projectile on that frame.
        yield return new WaitForSeconds(0.075f);
        if (combatState != HunterCombatState.Attacking || currentWeapon != WeaponType.Bow)
            yield break;

        Vector2 origin = firePoint != null
            ? (Vector2)firePoint.position
            : (hasCustomBowHolder && bowHolder != null ? (Vector2)bowHolder.position : (Vector2)transform.TransformPoint(muzzleLocal));
        Vector2 aim = target - origin;
        if (aim.sqrMagnitude > 0.001f) direction = aim.normalized;
        SpawnArrow(origin, direction, speed, damage, isPiercing);
        DungeonEater.Polish.GameJuice.PlayerShoot(isPiercing);
    }

    private void SpawnArrow(Vector2 origin, Vector2 direction, float speed, float damage, bool isPiercing)
    {
        if (CheatOneHitKillEnabled) damage = CheatOneHitDamage;
        Vector3 spawnPos = new Vector3(origin.x, origin.y, transform.position.z);
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Quaternion rot = Quaternion.Euler(0, 0, angle);

        // Fallback nạp prefab từ Resources nếu chưa gán ở Inspector
        if (isPiercing && magicArrowPrefab == null && magicArrowSprite == null)
        {
            magicArrowPrefab = Resources.Load<GameObject>("VFX/Projectile_MagicArrow");
        }
        if (!isPiercing && normalArrowPrefab == null && normalArrowSprite == null)
        {
            normalArrowPrefab = Resources.Load<GameObject>("VFX/Projectile_Arrow");
        }

        GameObject arrowObj = null;
        if (isPiercing && magicArrowPrefab != null)
        {
            arrowObj = Instantiate(magicArrowPrefab, spawnPos, rot);
        }
        else if (!isPiercing && normalArrowPrefab != null)
        {
            arrowObj = Instantiate(normalArrowPrefab, spawnPos, rot);
        }
        else
        {
            // Tự động sinh mũi tên runtime nếu chưa gán prefab
            arrowObj = new GameObject(isPiercing ? "MagicArrowProjectile" : "ArrowProjectile");
            arrowObj.transform.position = spawnPos;
            arrowObj.transform.rotation = rot;

            var sr = arrowObj.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Projectiles_VFX";
            sr.sortingOrder = 6000;

            Sprite chosenSprite = null;
            if (isPiercing && magicArrowSprite != null)
            {
                chosenSprite = magicArrowSprite;
            }
            else if (!isPiercing && normalArrowSprite != null)
            {
                chosenSprite = normalArrowSprite;
            }
            else if (defaultArrowSprite != null)
            {
                chosenSprite = defaultArrowSprite;
            }
            #if UNITY_EDITOR
            else
            {
                chosenSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    isPiercing ? "Assets/Sprites/Detailed/VFX_Arrow_Magic_0.png" : "Assets/Sprites/Detailed/VFX_Arrow_Normal_0.png");
            }
            #endif
            sr.sprite = chosenSprite;

            var col = arrowObj.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.8f, 0.25f);
        }

        // Bỏ qua hoàn toàn va chạm giữa Player và Mũi tên vừa bắn ra
        Collider2D[] playerCols = GetComponentsInChildren<Collider2D>();
        Collider2D[] arrowCols = arrowObj.GetComponentsInChildren<Collider2D>();
        foreach (var pCol in playerCols)
        {
            foreach (var aCol in arrowCols)
            {
                if (pCol != null && aCol != null)
                {
                    Physics2D.IgnoreCollision(pCol, aCol, true);
                }
            }
        }

        var arrowProj = arrowObj.GetComponent<NguyenVanHai.Combat.ArrowProjectile>();
        if (arrowProj == null) arrowProj = arrowObj.AddComponent<NguyenVanHai.Combat.ArrowProjectile>();
        arrowProj.Initialize(direction, damage, speed, isPiercing);
    }

    private IEnumerator ResetAttackState(float duration)
    {
        yield return new WaitForSeconds(duration);
        if (combatState == HunterCombatState.Attacking)
        {
            combatState = HunterCombatState.Normal;
        }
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
                bowCenterOffset = bowHolder.localPosition;
                hasCustomBowHolder = true;
            }
            else
            {
                GameObject bowGo = new GameObject("BowVisual");
                bowGo.transform.SetParent(transform, false);
                bowHolder = bowGo.transform;
                bowCenterOffset = Vector3.zero;
                hasCustomBowHolder = false;
            }
        }
        else
        {
            bowCenterOffset = bowHolder.localPosition;
            hasCustomBowHolder = true;
        }

        bowSpriteRenderer = bowHolder.GetComponent<SpriteRenderer>();
        if (bowSpriteRenderer == null)
        {
            bowSpriteRenderer = bowHolder.gameObject.AddComponent<SpriteRenderer>();
        }

        bowSpriteRenderer.sortingLayerName = "Entities";
        bowSpriteRenderer.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 5000) + 10;

        #if UNITY_EDITOR
        if (normalBowSprite == null)
            normalBowSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Members/NguyenVanHai/Sprites/Details/weapon_bow.png");
        if (drawnBowSprite == null)
            drawnBowSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Members/NguyenVanHai/Sprites/Details/weapon_bow_2.png");
        #endif

        if (normalBowSprite != null)
        {
            bowSpriteRenderer.sprite = normalBowSprite;
        }

        UpdateBowVisual();
    }

    private void UpdateBowVisual()
    {
        if (bowHolder == null) return;

        // The new character clips already contain the bow while drawing and releasing.
        bool characterShowsBow = hasParamIsChargingBow
            && (combatState == HunterCombatState.ChargingBow || Time.time < bowReleaseEndTime);
        bool isBowActive = currentWeapon == WeaponType.Bow
            && combatState != HunterCombatState.Dead && !characterShowsBow;
        if (bowHolder.gameObject.activeSelf != isBowActive)
        {
            bowHolder.gameObject.SetActive(isBowActive);
        }

        if (!isBowActive) return;

        // Cập nhật sprite: khi gồng tụ lực dùng drawnBowSprite (weapon_bow_2), bình thường dùng normalBowSprite (weapon_bow)
        if (bowSpriteRenderer != null)
        {
            if (combatState == HunterCombatState.ChargingBow && drawnBowSprite != null)
            {
                bowSpriteRenderer.sprite = drawnBowSprite;
            }
            else if (normalBowSprite != null)
            {
                bowSpriteRenderer.sprite = normalBowSprite;
            }
        }

        // Hướng ngắm theo chuột
        Vector2 aimDir = GetMouseAimDirection();
        float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;

        // Vị trí bow xoay quanh đúng tâm gốc bạn đã đặt sẵn (vd: giữa ngực) + nhích nhẹ theo hướng ngắm
        bowHolder.localPosition = bowCenterOffset + (Vector3)(aimDir * 0.35f);
        bowHolder.localRotation = Quaternion.Euler(0f, 0f, angle);

        // Lật Y khi nhìn sang bên trái để cây cung không bị lộn ngược
        if (bowSpriteRenderer != null)
        {
            bowSpriteRenderer.flipY = (aimDir.x < 0f);
        }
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
        if (DungeonEater.Session.GameSessionManager.Instance != null)
        {
            DungeonEater.Session.GameSessionManager.Instance.SetPlayerHealth(currentHealth, maxHealth);
        }
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        DungeonEater.Polish.GameJuice.PlayerHurt(transform.position, damage);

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
        if (potionCount <= 0) return;
        if (currentHealth >= maxHealth) return;

        potionCount--;
        float healed = Mathf.Min(maxHealth, currentHealth + potionHealAmount) - currentHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + potionHealAmount);
        DungeonEater.Polish.GameJuice.PlayerHealed(transform.position, healed);

        if (DungeonEater.Session.GameSessionManager.Instance != null)
        {
            DungeonEater.Session.GameSessionManager.Instance.SetPlayerHealth(currentHealth, maxHealth);
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnPotionCountChanged?.Invoke(potionCount);
    }

    /// <summary>
    /// Hồi đầy Máu và Thể lực (dùng cho Rương Tiếp Tế / Suối hồi phục trong Dungeon).
    /// </summary>
    public float RestoreFullHealthAndStamina()
    {
        float healed = Mathf.Max(0f, maxHealth - currentHealth);
        currentHealth = maxHealth;
        currentStamina = maxStamina;

        if (healed > 0f)
        {
            DungeonEater.Polish.GameJuice.PlayerHealed(transform.position, healed);
        }

        if (DungeonEater.Session.GameSessionManager.Instance != null)
        {
            DungeonEater.Session.GameSessionManager.Instance.SetPlayerHealth(currentHealth, maxHealth);
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        return healed;
    }

    private void Die()
    {
        combatState = HunterCombatState.Dead;
        rb.velocity = Vector2.zero;
        DungeonEater.Polish.GameJuice.PlayerDied(transform.position);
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

    private void UpdateAnimator(Vector2 direction, bool isMoving)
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
        if (hasParamIsChargingBow) animator.SetBool(hashIsChargingBow, false);

        if (hasParamIsAttack)
        {
            animator.SetBool(hashIsAttack, true);
            StartCoroutine(ResetIsAttackParam(0.25f));
        }
        else if (hasParamAttack)
        {
            animator.SetTrigger(hashAttack);
        }
    }

    private IEnumerator ResetIsAttackParam(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (animator != null && hasParamIsAttack)
        {
            animator.SetBool(hashIsAttack, false);
        }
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
        hashWeaponType = Animator.StringToHash(weaponTypeParam);
        hashIsChargingBow = Animator.StringToHash("IsChargingBow");
        hashTeleport = Animator.StringToHash("Teleport");

        foreach (var param in animator.parameters)
        {
            if (param.name == moveXParam) hasParamMoveX = true;
            else if (param.name == moveYParam) hasParamMoveY = true;
            else if (param.name == isMovingParam) hasParamIsMoving = true;
            else if (param.name == attackTrigger) hasParamAttack = true;
            else if (param.name == isAttackParam) hasParamIsAttack = true;
            else if (param.name == dashTrigger) hasParamDash = true;
            else if (param.name == weaponTypeParam) hasParamWeaponType = true;
            else if (param.name == "IsChargingBow") hasParamIsChargingBow = true;
            else if (param.name == "Teleport") hasParamTeleport = true;
        }
    }

    public void PlayTeleportAnimation()
    {
        if (animator != null && hasParamTeleport)
            animator.SetTrigger(hashTeleport);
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
