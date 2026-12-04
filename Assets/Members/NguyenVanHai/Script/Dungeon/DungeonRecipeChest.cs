using System.Collections.Generic;
using DungeonEater.Session;
using DungeonEater.Tavern;
using UnityEngine;

namespace NguyenVanHai.Dungeon
{
    public sealed class DungeonRecipeChest : MonoBehaviour
    {
        [SerializeField] private string[] recipeIds;
        [SerializeField] private float interactRadius = 1.6f;

        private HunterPlayer hunter;
        private SpriteRenderer spriteRenderer;
        private Color closedColor;
        private bool nearby;
        private bool opened;

        private void Start()
        {
            hunter = FindObjectOfType<HunterPlayer>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null) closedColor = spriteRenderer.color;
            RefreshState();
        }

        private void Update()
        {
            if (opened || hunter == null || Time.timeScale == 0f) return;

            nearby = Vector2.Distance(hunter.transform.position, transform.position) <= interactRadius;
            if (nearby && Input.GetKeyDown(KeyCode.F)) TryOpen();
        }

        public bool TryOpen()
        {
            var session = GameSessionManager.Instance;
            if (session == null || opened || recipeIds == null || recipeIds.Length == 0) return false;

            var unlocked = new List<string>();
            foreach (string recipeId in recipeIds)
            {
                var recipe = RestaurantDatabase.GetRecipe(recipeId);
                if (recipe == null || !session.TryUnlockRecipe(recipeId)) continue;
                unlocked.Add(RestaurantDatabase.GetItem(recipe.dishId)?.displayName ?? recipeId);
            }

            RefreshState();
            if (unlocked.Count == 0) return false;

            DungeonBannerToast.Show($"Đã ghi công thức vào sổ: {string.Join(", ", unlocked)}.",
                new Color(1f, 0.84f, 0.45f), 3.5f);
            return true;
        }

        private void RefreshState()
        {
            var session = GameSessionManager.Instance;
            opened = session != null && recipeIds != null && recipeIds.Length > 0 &&
                System.Array.TrueForAll(recipeIds, session.IsRecipeUnlocked);
            if (spriteRenderer != null)
                spriteRenderer.color = opened ? Color.Lerp(closedColor, Color.gray, 0.55f) : closedColor;
        }

        private void OnGUI()
        {
            if (!nearby || opened || Time.timeScale == 0f || Camera.main == null) return;
            Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up);
            if (screen.z <= 0f) return;
            GUI.Box(new Rect(screen.x - 100f, Screen.height - screen.y - 28f, 200f, 28f), "[F] Mở rương công thức");
        }
    }
}
