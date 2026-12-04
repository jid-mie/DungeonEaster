using System;
using System.Collections;
using UnityEngine;
using NguyenVanHai.Combat;

namespace NguyenVanHai.Enemies
{
    /// <summary>
    /// Lớp cơ sở trừu tượng cho toàn bộ Quái vật và Boss trong Dungeon.
    /// - Quản lý Máu (HP), di chuyển vật lý Rigidbody2D, Animator.
    /// - Hỗ trợ Cảnh báo Đỏ Rực trên thân Quái/Boss trước khi ra đòn (PlayRedWarningRoutine).
    /// - Hỗ trợ Quãng nghỉ bắt buộc sau đòn đánh (EnterPostAttackRestRoutine) để không spam đòn liên tục.
    /// - Chống lỗi Boss bị đẩy trôi bởi va chạm vật lý hoặc Knockback (isBoss + SetPhysicsLocked).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public abstract class EnemyBase : MonoBehaviour
    {
        [Header("--- Chỉ số Sinh tồn (Vitals) ---")]
        [SerializeField] protected float maxHealth = 40f;
        [SerializeField] protected float currentHealth;
        [SerializeField] protected float moveSpeed = 2.5f;
        [SerializeField] protected float attackDamage = 8f;

        [Header("--- Phạm vi Phát hiện & Tấn công ---")]
        [SerializeField] protected float detectRange = 8f;
        [SerializeField] protected float attackRange = 1.5f;
        [SerializeField] protected float attackCooldown = 2.2f;

        [Header("--- Rơi đồ khi chết (Loot Drop) ---")]
        [SerializeField] protected string dropItemId = "slime_gel";
        [SerializeField] protected string dropItemName = "Chất nhầy dẻo";
        [SerializeField] protected int dropCount = 1;
        [SerializeField] protected Sprite dropIcon;
        [Tooltip("0 = tự nhận diện tầng từ object cha Dungeon1..5 để rơi đúng nguyên liệu theo GDD 7.1")]
        [SerializeField] protected int floorOverride = 0;

        // Trạng thái AI
        public enum AIState { Idle, Chase, Attack, Hurt, Dead }
        [SerializeField] protected AIState currentState = AIState.Idle;

        // Components
        protected Rigidbody2D rb;
        protected Collider2D col;
        protected SpriteRenderer sr;
        protected Animator anim;
        protected DamageFlash flash;
        protected HunterPlayer targetPlayer;

        protected float lastAttackTime = -99f;
        protected float postAttackRestUntil = -99f;
        protected bool isAttacking = false;
        protected bool isDead = false;
        protected bool isBoss = false;
        protected Color baseTintColor = Color.white;

        public bool IsAlive => !isDead && currentHealth > 0;
        public bool IsBoss => isBoss;
        public float HealthPercent => Mathf.Clamp01(currentHealth / maxHealth);
        public event Action<EnemyBase> OnDeath;

        // Đóng băng do Lựu Đạn Băng (DungeonEater.Tavern.Combat.ThrowableItems): quái đứng im, không đuổi, không ra đòn mới.
        private float frozenUntil = -1f;
        private bool animPausedByFreeze;
        public bool IsFrozen => Time.time < frozenUntil;
        public void Freeze(float seconds)
        {
            if (isDead) return;
            frozenUntil = Mathf.Max(frozenUntil, Time.time + seconds);
        }

        protected virtual void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            sr = GetComponent<SpriteRenderer>();
            anim = GetComponent<Animator>();

            flash = GetComponent<DamageFlash>();
            if (flash == null) flash = gameObject.AddComponent<DamageFlash>();

            currentHealth = maxHealth;
            if (rb != null)
            {
                rb.gravityScale = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                // Nếu là Boss: Tăng khối lượng cực đại để Player va vào không bao giờ đẩy trôi được Boss
                if (isBoss)
                {
                    rb.mass = 10000f;
                    rb.drag = 25f;
                }
                else
                {
                    rb.mass = 20f;
                    rb.drag = 10f;
                }
            }
        }

        protected virtual void Start()
        {
            FindPlayer();
            if (!isBoss)
            {
                ApplyFloorSpecificCommonDrop();
            }
        }

        /// <summary>
        /// Tự gán đúng nguyên liệu rơi (Bảng 7.1) và chỉ số HP / ATK (Bảng 7.3) theo từng tầng Dungeon1..5
        /// cho 3 loài quái thường (Slime, Nấm, Bọ) mà không cần chỉnh tay hàng chục con quái.
        /// </summary>
        private void ApplyFloorSpecificCommonDrop()
        {
            int floor = floorOverride > 0 ? floorOverride : DetectFloorFromHierarchy();
            if (floor <= 0) return;

            bool isSlime = this is SlimeAI;
            bool isSpore = this is SporeShooterAI;
            bool isBeetle = this is BeetleMeleeAI;
            if (!isSlime && !isSpore && !isBeetle) return;

            int idx = Mathf.Clamp(floor - 1, 0, 4);

            // Bảng 7.3 Dungeon Eater.md: HP & ATK tăng ~1.5x qua mỗi tầng (1..5)
            float[] slimeHp   = { 40f, 60f, 90f, 135f, 200f };
            float[] slimeAtk  = { 8f,  12f, 18f, 26f,  38f };
            float[] sporeHp   = { 30f, 45f, 70f, 105f, 160f };
            float[] sporeAtk  = { 10f, 15f, 22f, 32f,  45f };
            float[] beetleHp  = { 60f, 90f, 135f, 200f, 300f };
            float[] beetleAtk = { 12f, 18f, 26f,  38f,  55f };

            if (isSlime)
            {
                maxHealth = slimeHp[idx];
                attackDamage = slimeAtk[idx];
            }
            else if (isSpore)
            {
                maxHealth = sporeHp[idx];
                attackDamage = sporeAtk[idx];
            }
            else
            {
                maxHealth = beetleHp[idx];
                attackDamage = beetleAtk[idx];
            }
            currentHealth = maxHealth;

            switch (floor)
            {
                case 1:
                    if (isSpore) { dropItemId = "cave_mushroom"; dropItemName = "Nấm hang phát quang"; }
                    else if (isSlime) { dropItemId = "slime_gel"; dropItemName = "Chất nhầy dẻo"; }
                    else { dropItemId = "bone_fragment"; dropItemName = "Mẩu xương vụn"; }
                    break;

                case 2:
                    if (isSlime) { dropItemId = "poison_moss"; dropItemName = "Củ rêu lọc độc"; }
                    else if (isBeetle) { dropItemId = "dried_meat"; dropItemName = "Thớ thịt khô"; }
                    else { dropItemId = "bone_fragment"; dropItemName = "Mẩu xương vụn"; }
                    break;

                case 3:
                    if (isSlime) { dropItemId = "frozen_slime"; dropItemName = "Dịch Slime đông lạnh"; }
                    else { dropItemId = "snow_crystal"; dropItemName = "Tinh thể tuyết vụn"; }
                    break;

                case 4:
                case 5:
                    if (isBeetle) { dropItemId = "dried_meat"; dropItemName = "Thớ thịt khô"; }
                    else { dropItemId = "fire_shard"; dropItemName = "Hỏa thạch vụn"; }
                    break;
            }
        }

        private int DetectFloorFromHierarchy()
        {
            Transform cur = transform;
            while (cur != null)
            {
                string n = cur.name;
                if (n.IndexOf("Dungeon1", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
                if (n.IndexOf("Dungeon2", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
                if (n.IndexOf("Dungeon3", StringComparison.OrdinalIgnoreCase) >= 0) return 3;
                if (n.IndexOf("Dungeon4", StringComparison.OrdinalIgnoreCase) >= 0) return 4;
                if (n.IndexOf("Dungeon5", StringComparison.OrdinalIgnoreCase) >= 0) return 5;
                cur = cur.parent;
            }
            return 0;
        }

        protected virtual void Update()
        {
            if (isDead) return;

            // Đang bị đóng băng: dừng AI và đứng hình animation; hết băng thì chạy lại animation
            if (IsFrozen)
            {
                if (rb != null) rb.velocity = Vector2.zero;
                if (anim != null && anim.speed != 0f) { anim.speed = 0f; animPausedByFreeze = true; }
                return;
            }
            if (animPausedByFreeze)
            {
                if (anim != null) anim.speed = 1f;
                animPausedByFreeze = false;
            }

            if (targetPlayer == null || !targetPlayer.isActiveAndEnabled)
            {
                FindPlayer();
                if (targetPlayer == null) return;
            }

            // Nếu đang trong thời gian đứng nghỉ sau đòn đánh -> Đứng yên tuyệt đối, không đuổi, không ra đòn mới
            if (!isAttacking && Time.time < postAttackRestUntil)
            {
                currentState = AIState.Idle;
                if (rb != null) rb.velocity = Vector2.zero;
                UpdateAnimator();
                return;
            }

            float dist = Vector2.Distance(transform.position, targetPlayer.transform.position);

            UpdateAI(dist);
            UpdateAnimator();
        }

        protected void FindPlayer()
        {
            targetPlayer = FindObjectOfType<HunterPlayer>();
        }

        protected abstract void UpdateAI(float distanceToPlayer);

        /// <summary>
        /// Khóa/Mở vị trí vật lý Rigidbody2D:
        /// Khi Boss đứng yên gồng chiêu, bắn xa hoặc đứng nghỉ, khóa FreezeAll để không bị bất kỳ lực nào đẩy trôi.
        /// </summary>
        protected void SetPhysicsLocked(bool locked)
        {
            if (rb == null) return;
            if (locked)
            {
                rb.velocity = Vector2.zero;
                rb.constraints = RigidbodyConstraints2D.FreezeAll;
            }
            else
            {
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            }
        }

        /// <summary>
        /// Hiệu ứng đổi màu thân Quái / Boss sang ĐỎ RỰC CẢNH BÁO (nhấp nháy đỏ tươi + phồng nhẹ)
        /// trong suốt thời gian chuẩn bị ra đòn (kể cả đòn bắn xa, cận chiến, lao, nhảy dậm).
        /// </summary>
        protected IEnumerator PlayRedWarningRoutine(float duration, float scaleMultiplier = 1.10f)
        {
            SetPhysicsLocked(true);

            if (flash != null)
            {
                flash.StopFlashImmediate();
                flash.IsWarningActive = true;
            }

            Vector3 origScale = transform.localScale;
            Color redBright = new Color(1f, 0.15f, 0.15f, 1f);
            Color redDeep = new Color(1f, 0.42f, 0.12f, 1f);

            float elapsed = 0f;
            float safeDur = Mathf.Max(0.1f, duration);

            while (elapsed < safeDur && IsAlive)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / safeDur);

                // Nhấp nháy đỏ rực nhanh dần khi sắp ra đòn
                float pulse = (Mathf.Sin(elapsed * Mathf.Lerp(14f, 28f, t)) + 1f) * 0.5f;
                if (sr != null)
                {
                    sr.color = Color.Lerp(redBright, redDeep, pulse);
                }

                float curScale = Mathf.Lerp(1f, scaleMultiplier, Mathf.Sin(t * Mathf.PI));
                transform.localScale = new Vector3(origScale.x * curScale, origScale.y * curScale, origScale.z);

                yield return null;
            }

            transform.localScale = origScale;
            if (sr != null)
            {
                sr.color = baseTintColor;
            }
            if (flash != null)
            {
                flash.BaseColor = baseTintColor;
                flash.IsWarningActive = false;
            }

            SetPhysicsLocked(false);
        }

        /// <summary>
        /// Quãng nghỉ bắt buộc sau mỗi đòn đánh:
        /// Quái/Boss đứng yên tại chỗ thở dốc trong restDuration giây, khóa mọi đòn kế tiếp để Player có cơ hội phản công.
        /// </summary>
        protected IEnumerator EnterPostAttackRestRoutine(float restDuration)
        {
            SetPhysicsLocked(true);
            currentState = AIState.Idle;
            postAttackRestUntil = Time.time + restDuration;
            lastAttackTime = Time.time;

            yield return new WaitForSeconds(restDuration);

            SetPhysicsLocked(false);
            lastAttackTime = Time.time;
            isAttacking = false;
            currentState = AIState.Idle;
        }

        protected virtual void UpdateAnimator()
        {
            if (anim == null || !anim.isActiveAndEnabled) return;

            Vector2 vel = rb != null ? rb.velocity : Vector2.zero;
            bool moving = vel.sqrMagnitude > 0.05f && !isAttacking && Time.time >= postAttackRestUntil;

            TrySetAnimFloat("MoveX", vel.normalized.x);
            TrySetAnimFloat("MoveY", vel.normalized.y);
            TrySetAnimBool("IsMoving", moving);
        }

        public virtual void TakeDamage(float dmg, Vector2 knockback = default)
        {
            if (isDead) return;

            currentHealth -= dmg;
            if (flash != null) flash.Flash();
            DungeonEater.Polish.GameJuice.EnemyHit(this, dmg, currentHealth <= 0);

            // Boss miễn nhiễm 100% với đẩy lùi (Knockback). Quái thường chỉ bị đẩy nhẹ khi không đang gồng chiêu.
            if (!isBoss && !isAttacking && knockback != Vector2.zero && rb != null)
            {
                rb.AddForce(knockback * 0.4f, ForceMode2D.Impulse);
            }

            if (anim != null)
            {
                TrySetAnimBool("IsAttacked", true);
                TrySetAnimBool("isAttacked", true);

                if (anim.HasState(0, Animator.StringToHash("attacked")))
                    anim.Play("attacked", 0, 0f);
                else if (anim.HasState(0, Animator.StringToHash("slimeAttacked")))
                    anim.Play("slimeAttacked", 0, 0f);

                StartCoroutine(ResetAttackedAnim(0.2f));
            }

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        private IEnumerator ResetAttackedAnim(float delay)
        {
            yield return new WaitForSeconds(delay);
            TrySetAnimBool("IsAttacked", false);
            TrySetAnimBool("isAttacked", false);
        }

        protected virtual void Die()
        {
            if (isDead) return;
            isDead = true;
            currentState = AIState.Dead;

            SetPhysicsLocked(false);
            if (rb != null) rb.velocity = Vector2.zero;
            if (col != null) col.enabled = false;
            if (flash != null) flash.IsWarningActive = false;

            SpawnLoot();
            DungeonEater.Polish.GameJuice.EnemyDied(this);

            OnDeath?.Invoke(this);

            StartCoroutine(FadeAndDestroyRoutine());
        }

        protected virtual void SpawnLoot()
        {
            Sprite resolvedIcon = dropIcon;
            if (resolvedIcon == null && DungeonEater.Session.GameSessionManager.Instance != null)
            {
                resolvedIcon = DungeonEater.Session.GameSessionManager.Instance.GetIcon(dropItemId);
            }
            if (resolvedIcon == null)
            {
                var invUI = FindObjectOfType<NguyenVanHai.UI.DungeonInventoryUI>();
                if (invUI != null) resolvedIcon = invUI.GetItemIcon(dropItemId);
            }

            var dropGo = new GameObject($"Loot_{dropItemId}");
            dropGo.transform.position = transform.position;
            Transform floorRoot = transform.root;
            if (floorRoot != null && floorRoot != transform)
            {
                dropGo.transform.SetParent(floorRoot, true);
            }
            var loot = dropGo.AddComponent<LootDrop>();
            loot.Setup(dropItemId, dropItemName, dropCount, resolvedIcon);

            var dropSr = dropGo.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                dropSr.sortingLayerID = sr.sortingLayerID;
                dropSr.sortingOrder = sr.sortingOrder + 5;
            }
            else
            {
                dropSr.sortingLayerName = "Entities";
                dropSr.sortingOrder = 5100;
            }
        }

        protected IEnumerator FadeAndDestroyRoutine()
        {
            float elapsed = 0f;
            float duration = 0.5f;
            Color startColor = sr != null ? sr.color : Color.white;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float a = Mathf.Lerp(1f, 0f, elapsed / duration);
                if (sr != null) sr.color = new Color(startColor.r, startColor.g, startColor.b, a);
                yield return null;
            }

            Destroy(gameObject);
        }

        protected void TrySetAnimBool(string paramName, bool val)
        {
            if (anim == null) return;
            foreach (var p in anim.parameters)
            {
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Bool)
                {
                    anim.SetBool(paramName, val);
                    return;
                }
            }
        }

        protected void TrySetAnimFloat(string paramName, float val)
        {
            if (anim == null) return;
            foreach (var p in anim.parameters)
            {
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Float)
                {
                    anim.SetFloat(paramName, val);
                    return;
                }
            }
        }
    }
}
