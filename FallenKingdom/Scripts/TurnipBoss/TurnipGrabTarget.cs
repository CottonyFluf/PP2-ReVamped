//  NOTE: Player capture adapter. This is what temporarily disables normal controls and safely restores them.
using UnityEngine;

namespace FallenKingdom
{
    // Temporary player-control adapter for the starter's CharacterController and melee scripts.
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class TurnipGrabTarget : MonoBehaviour
    {
        //  NOTE: Store references to movement, health and attacks so the boss can temporarily take control of the
        //  NOTE: player.
        private CharacterController controller;
        private Health health;
        private PlayerController movement;
        private MeleeAttack melee;
        //  NOTE: The owner identifies which boss currently holds the player, preventing another boss from releasing
        //  NOTE: that grab.
        private TurnipBoss owner;
        //  NOTE: Remember which control scripts were enabled before the grab so their original states can be
        //  NOTE: restored.
        private bool restoreMovement, restoreMelee, acquired;
        //  NOTE: Unity runs Awake during initialization. GetComponent finds scripts attached to this same
        //  NOTE: GameObject.
        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            movement = GetComponent<PlayerController>();
            melee = GetComponent<MeleeAttack>();
        }
        //  NOTE: Subscribe to the death event: if the player dies while grabbed, release the capture immediately.
        private void OnEnable() => health.Died += ReleaseImmediately;
        //  NOTE: Remove the event subscription and release the grab when this component is disabled.
        private void OnDisable() { health.Died -= ReleaseImmediately; ReleaseImmediately(); }
        //  NOTE: Return true if the boss successfully grabs the player; otherwise return false.
        public bool TryAcquire(TurnipBoss boss)
        {
            //  NOTE: | boss|Reject grabs when already held, dead, disabled, or missing a valid boss.
            if (acquired || boss == null || health.IsDead || !controller.enabled || !isActiveAndEnabled) return false;
            owner = boss;
            acquired = true;
            //  NOTE: Save the previous control settings before switching them off.
            restoreMovement = movement != null && movement.enabled;
            restoreMelee = melee != null && melee.enabled;
            //  NOTE: Disable player-controlled movement and melee, but leave the CharacterController available for
            //  NOTE: scripted movement.
            if (movement != null) movement.enabled = false;
            if (melee != null) melee.enabled = false;
            return true;
        }
        //  NOTE: Verify that the caller owns the current grab.
        public bool IsHeldBy(TurnipBoss boss) => acquired && owner == boss;
        //  NOTE: Move toward the requested world position using the controller so the player respects solid
        //  NOTE: obstacles.
        public void MoveTo(Vector3 position)
        {
            //  NOTE: | boss|Reject grabs when already held, dead, disabled, or missing a valid boss.
            if (acquired && controller.enabled) controller.Move(position - transform.position);
        }
        //  NOTE: Only the owning boss can request a normal release.
        public void Release(TurnipBoss boss) { if (IsHeldBy(boss)) ReleaseImmediately(); }
        //  NOTE: Reset ownership and restore both scripts to their saved enabled or disabled state.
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
