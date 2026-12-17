// BEGINNER NOTE: Summoned enemy factory and falling animation. Reuses the starter combat and enemy scripts.
using System.Collections;
using UnityEngine;

namespace FallenKingdom
{
    // Creates a simple enemy above the arena. Its AI and collision are enabled only on landing.
    public sealed class TurnipSummon : MonoBehaviour
    {
        // BEGINNER NOTE: These references link the spawned enemy to the existing health, movement, combat and AI systems.
        private Health health;
        private CharacterController controller;
        private EnemyController brain;
        private MeleeAttack melee;
        private GameObject warning;
        private GameObject model;
        // BEGINNER NOTE: Store the ground destination and how long to wait before and during the fall.
        private Vector3 landing;
        private float delay, duration;
        // BEGINNER NOTE: Expose the enemy's death status so the boss can count living summons.
        public bool IsDefeated => health != null && health.IsDead;

        // BEGINNER NOTE: A static factory method builds and returns a new enemy at runtime; no prefab is required for this
        // BEGINNER NOTE: prototype.
        public static TurnipSummon Create(Vector3 spot, float height, float warningTime,
            float fallTime, Health player, int actorLayer)
        {
            var root = new GameObject("Turnip Sprout");
            // BEGINNER NOTE: Keep the object inactive while setting its values, so its gameplay scripts do not start too early.
            root.SetActive(false);
            root.layer = actorLayer;
            // BEGINNER NOTE: Place the enemy above the intended landing point.
            root.transform.position = spot + Vector3.up * height;
            var drop = root.AddComponent<TurnipSummon>();
            drop.landing = spot;
            drop.delay = Mathf.Max(0.1f, warningTime);
            drop.duration = Mathf.Max(0.1f, fallTime);
            // BEGINNER NOTE: Set up collision dimensions, but leave movement disabled until landing.
            drop.controller = root.AddComponent<CharacterController>();
            drop.controller.height = 1.4f;
            drop.controller.radius = 0.35f;
            drop.controller.center = Vector3.up * 0.7f;
            drop.controller.stepOffset = 0.2f;
            drop.controller.enabled = false;
            // BEGINNER NOTE: Reuse the general Health component and set enemy faction and starting HP.
            drop.health = root.AddComponent<Health>();
            drop.health.faction = Faction.Enemy;
            drop.health.maxHealth = 25;
            // BEGINNER NOTE: Configure a basic melee attack using the shared combat script.
            drop.melee = root.AddComponent<MeleeAttack>();
            drop.melee.damage = 5;
            drop.melee.range = 1.6f;
            drop.melee.cooldown = 1.5f;
            drop.melee.windup = 0.4f;
            drop.melee.strikeHeight = 0.8f;
            drop.melee.targetMask = ~0;
            // BEGINNER NOTE: The bit shift selects the actor layer; the ~ operator inverts the mask so that layer is excluded.
            drop.melee.obstructionMask = ~(1 << actorLayer);
            drop.melee.enabled = false;
            // BEGINNER NOTE: Configure the shared enemy AI with its target, movement speed and attack range. Keep it disabled
            // BEGINNER NOTE: while falling.
            drop.brain = root.AddComponent<EnemyController>();
            drop.brain.target = player;
            drop.brain.speed = 2.5f;
            drop.brain.detectionRange = 30f;
            drop.brain.leashRange = 40f;
            drop.brain.attackDistance = 1.2f;
            drop.brain.enabled = false;
            // BEGINNER NOTE: Use a primitive capsule as a temporary visual. Remove its separate collider because the root
            // BEGINNER NOTE: controls collision.
            drop.model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            drop.model.name = "Sprout placeholder";
            drop.model.GetComponent<Collider>().enabled = false;
            Destroy(drop.model.GetComponent<Collider>());
            drop.model.layer = actorLayer;
            drop.model.transform.SetParent(root.transform, false);
            drop.model.transform.localPosition = Vector3.up * 0.7f;
            drop.model.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            Tint(drop.model.GetComponent<Renderer>(), new Color(0.37f, 0.72f, 0.19f));
            drop.model.SetActive(false);
            // BEGINNER NOTE: Place an orange warning marker on the ground to show where the enemy will land.
            drop.warning = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drop.warning.name = "Summon landing tell";
            drop.warning.GetComponent<Collider>().enabled = false;
            Destroy(drop.warning.GetComponent<Collider>());
            drop.warning.transform.position = spot + Vector3.up * 0.025f;
            drop.warning.transform.localScale = new Vector3(1.4f, 0.025f, 1.4f);
            Tint(drop.warning.GetComponent<Renderer>(), new Color(1f, 0.5f, 0.1f));
            // BEGINNER NOTE: Activate the configured object. Unity can now run its initialization and Start coroutine.
            root.SetActive(true);
            return drop;
        }
        // BEGINNER NOTE: Wait for the landing warning, show the model, animate its fall, then enable gameplay components.
        private IEnumerator Start()
        {
            health.Died += OnDeath;
            yield return new WaitForSeconds(delay);
            model.SetActive(true);
            Vector3 start = transform.position;
            float t = 0f;
            while (t < duration)
            {
                t = Mathf.Min(duration, t + Time.deltaTime);
                // BEGINNER NOTE: Calculate fall progress between zero and one. Squaring it makes the drop accelerate visually.
                float fraction = t / duration;
                transform.position = Vector3.Lerp(start, landing, fraction * fraction);
                yield return null;
            }
            // BEGINNER NOTE: Snap exactly to the landing point and remove the warning before activating combat.
            transform.position = landing;
            if (warning != null) Destroy(warning);
            controller.enabled = true;
            melee.enabled = true;
            brain.enabled = true;
        }
        // BEGINNER NOTE: Stop any falling coroutine and disable gameplay components before destroying a defeated enemy.
        private void OnDeath()
        {
            StopAllCoroutines();
            controller.enabled = false;
            brain.enabled = false;
            melee.enabled = false;
            Destroy(gameObject);
        }
        // BEGINNER NOTE: Unsubscribe from health events and remove any warning marker left behind.
        private void OnDestroy()
        {
            if (health != null) health.Died -= OnDeath;
            if (warning != null) Destroy(warning);
        }
        // BEGINNER NOTE: Apply a per-renderer color using a MaterialPropertyBlock instead of modifying a shared material.
        private static void Tint(Renderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
