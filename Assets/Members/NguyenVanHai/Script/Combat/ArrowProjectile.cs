using System.Collections.Generic;
using NguyenVanHai.Enemies;
using UnityEngine;

namespace NguyenVanHai.Combat
{
    /// <summary>
    /// Mũi tên do Hunter bắn ra từ Cung (Bow), bay theo hướng trỏ chuột.
    /// Gây sát thương và hiệu ứng đẩy lùi nhẹ khi chạm trúng quái vật.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ArrowProjectile : MonoBehaviour
    {
        [Header("Thông số đường đạn")]
        [SerializeField] private float speed = 14f;
        [SerializeField] private float damage = 15f;
        [SerializeField] private float lifeTime = 3f;
        [SerializeField] private float knockbackForce = 2.5f;
        [SerializeField] private bool isPiercing = false;

        private Vector2 moveDirection;
        private Rigidbody2D rb;
        private bool finished;
        private readonly List<RaycastHit2D> contacts = new List<RaycastHit2D>(8);
        private readonly HashSet<EnemyBase> hitEnemies = new HashSet<EnemyBase>();
        private readonly ContactFilter2D contactFilter = new ContactFilter2D { useTriggers = true };

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
        }

        public void Initialize(Vector2 direction, float arrowDamage, float arrowSpeed = 14f, bool piercing = false)
        {
            moveDirection = direction.normalized;
            damage = arrowDamage;
            speed = arrowSpeed;
            isPiercing = piercing;

            // Xoay mũi tên hướng theo đường bay
            float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            rb.velocity = moveDirection * speed;
            Destroy(gameObject, lifeTime);
        }

        private void FixedUpdate()
        {
            if (finished || moveDirection.sqrMagnitude <= 0.001f) return;

            rb.Cast(moveDirection, contactFilter, contacts, speed * Time.fixedDeltaTime);
            contacts.Sort(CompareContacts);
            foreach (var contact in contacts)
            {
                if (!ResolveContact(contact.collider)) continue;
                rb.position += moveDirection * contact.distance;
                break;
            }
        }

        private static int CompareContacts(RaycastHit2D first, RaycastHit2D second)
        {
            int order = first.distance.CompareTo(second.distance);
            if (order != 0) return order;
            return IsBarrier(second.collider).CompareTo(IsBarrier(first.collider));
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            ResolveContact(other);
        }

        // Returns true when the arrow cannot travel beyond this contact.
        private bool ResolveContact(Collider2D other)
        {
            if (finished || other == null) return false;

            var enemy = other.GetComponentInParent<EnemyBase>();
            if (enemy != null)
            {
                if (!enemy.IsAlive || !hitEnemies.Add(enemy)) return false;
                HunterPlayer.ApplyCombatHit(enemy, damage, moveDirection * knockbackForce);
                if (!isPiercing)
                {
                    finished = true;
                    rb.velocity = Vector2.zero;
                    Destroy(gameObject);
                    return true;
                }
                return false;
            }

            if (IsBarrier(other))
            {
                finished = true;
                rb.velocity = Vector2.zero;
                Destroy(gameObject, 0.12f);
                return true;
            }

            return false;
        }

        internal static bool HasBarrierBetween(Vector2 start, Vector2 end)
        {
            if ((start - end).sqrMagnitude <= 0.0001f) return false;
            foreach (var hit in Physics2D.LinecastAll(start, end))
                if (IsBarrier(hit.collider)) return true;
            return false;
        }

        private static bool IsBarrier(Collider2D collider)
        {
            return collider != null && !collider.isTrigger
                && collider.GetComponentInParent<HunterPlayer>() == null
                && collider.GetComponentInParent<EnemyBase>() == null
                && collider.GetComponentInParent<ArrowProjectile>() == null;
        }
    }
}
