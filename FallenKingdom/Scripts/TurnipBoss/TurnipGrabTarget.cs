// BEGINNER NOTE: Player capture adapter. This is what temporarily disables normal controls and safely restores them.
using UnityEngine;

namespace FallenKingdom
{
    // Temporary player-control adapter for the starter's CharacterController and melee scripts.
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class TurnipGrabTarget : MonoBehaviour
    {
        // BEGINNER NOTE: Store references to movement, health and attacks so the boss can temporarily take control of the
        // BEGINNER NOTE: player.
        private CharacterController controller;
        private Health health;
        private PlayerController movement;
        private MeleeAttack melee;
        // BEGINNER NOTE: The owner identifies which boss currently holds the player, preventing another boss from releasing
        // BEGINNER NOTE: that grab.
        private TurnipBoss owner;
        // BEGINNER NOTE: Remember which control scripts were enabled before the grab so their original states can be
        // BEGINNER NOTE: restored.
        private bool restoreMovement, restoreMelee, acquired;
        // BEGINNER NOTE: Unity runs Awake during initialization. GetComponent finds scripts attached to this same
        // BEGINNER NOTE: GameObject.
        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            movement = GetComponent<PlayerController>();
            melee = GetComponent<MeleeAttack>();
        }
        // BEGINNER NOTE: Subscribe to the death event: if the player dies while grabbed, release the capture immediately.
        private void OnEnable() => health.Died += ReleaseImmediately;
        // BEGINNER NOTE: Remove the event subscription and release the grab when this component is disabled.
        private void OnDisable() { health.Died -= ReleaseImmediately; ReleaseImmediately(); }
        // BEGINNER NOTE: Return true if the boss successfully grabs the player; otherwise return false.
        public bool TryAcquire(TurnipBoss boss)
        {
            // BEGINNER NOTE: | boss|Reject grabs when already held, dead, disabled, or missing a valid boss.
            if (acquired || boss == null || health.IsDead || !controller.enabled || !isActiveAndEnabled) return false;
            owner = boss;
            acquired = true;
            // BEGINNER NOTE: Save the previous control settings before switching them off.
            restoreMovement = movement != null && movement.enabled;
            restoreMelee = melee != null && melee.enabled;
            // BEGINNER NOTE: Disable player-controlled movement and melee, but leave the CharacterController available for
            // BEGINNER NOTE: scripted movement.
            if (movement != null) movement.enabled = false;
            if (melee != null) melee.enabled = false;
            return true;
        }
        // BEGINNER NOTE: Verify that the caller owns the current grab.
        public bool IsHeldBy(TurnipBoss boss) => acquired && owner == boss;
        // BEGINNER NOTE: Move toward the requested world position using the controller so the player respects solid
        // BEGINNER NOTE: obstacles.
        public void MoveTo(Vector3 position)
        {
            // BEGINNER NOTE: | boss|Reject grabs when already held, dead, disabled, or missing a valid boss.
            if (acquired && controller.enabled) controller.Move(position - transform.position);
        }
        // BEGINNER NOTE: Only the owning boss can request a normal release.
        public void Release(TurnipBoss boss) { if (IsHeldBy(boss)) ReleaseImmediately(); }
        // BEGINNER NOTE: Reset ownership and restore both scripts to their saved enabled or disabled state.
        private void ReleaseImmediately()
        {
            if (!acquired) return;
            acquired = false;
            owner = null;
            if (movement != null) movement.enabled = restoreMovement;
            if (melee != null) melee.enabled = restoreMelee;
        }
    }
}
