// BEGINNER NOTE: Handles timed melee attacks, valid targets and damage.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FallenKingdom
{
    [RequireComponent(typeof(Health))]
    public sealed class MeleeAttack : MonoBehaviour
    {
        // BEGINNER NOTE: An attack has three phases: available, preparing the strike, and recovering after the strike.
        public enum Phase { Ready, Windup, Recovery }
        [Min(1)] public int damage = 25;
        [Min(0.1f)] public float range = 2f;
        [Range(1f, 360f)] public float arcDegrees = 110f;
        [Min(0)] public float windup = 0.15f;
        [Min(0.01f)] public float cooldown = 0.65f;
        public float strikeHeight = 1f;
        // BEGINNER NOTE: Layer masks define which objects can be hit and which objects block a melee attack.
        public LayerMask targetMask = ~0;
        public LayerMask obstructionMask;
        public Phase CurrentPhase { get; private set; }
        public bool IsBusy => CurrentPhase != Phase.Ready;
        public event Action SwingStarted;
        public event Action SwingResolved;
        private Health owner;
        private float hitAt, readyAt;
        // BEGINNER NOTE: A HashSet stores unique targets so one attack cannot damage the same enemy twice through multiple
        // BEGINNER NOTE: colliders.
        private readonly HashSet<Health> hitTargets = new HashSet<Health>();
        // BEGINNER NOTE: Find the Health component that owns this attack.
        private void Awake() => owner = GetComponent<Health>();

        // BEGINNER NOTE: Start an attack only if the owner is alive and ready; calculate when the hit and recovery will
        // BEGINNER NOTE: occur.
        public bool TryAttack()
        {
            if (owner.IsDead || IsBusy) return false;
            CurrentPhase = Phase.Windup;
            hitAt = Time.time + Mathf.Max(0f, windup);
            readyAt = Time.time + Mathf.Max(cooldown, windup + 0.05f);
            SwingStarted?.Invoke();
            return true;
        }
        // BEGINNER NOTE: Check attack timers every frame and transition from windup to recovery to ready.
        private void Update()
        {
            if (owner.IsDead) { CurrentPhase = Phase.Ready; return; }
            if (CurrentPhase == Phase.Windup && Time.time >= hitAt)
            {
                CurrentPhase = Phase.Recovery;
                ResolveHit();
                SwingResolved?.Invoke();
            }
            if (CurrentPhase == Phase.Recovery && Time.time >= readyAt) CurrentPhase = Phase.Ready;
        }
        // BEGINNER NOTE: Cancel the current attack phase when this script is disabled, such as during a boss grab.
        private void OnDisable() => CurrentPhase = Phase.Ready;
        // BEGINNER NOTE: Search for colliders in range, then filter by faction, angle, obstructions and duplicate hits.
        private void ResolveHit()
        {
            Vector3 origin = transform.position + Vector3.up * strikeHeight;
            // BEGINNER NOTE: OverlapSphere finds nearby colliders within the melee range and selected layers.
            Collider[] candidates = Physics.OverlapSphere(origin, range, targetMask, QueryTriggerInteraction.Ignore);
            hitTargets.Clear();
            foreach (Collider candidate in candidates)
            {
                // BEGINNER NOTE: GetComponentInParent finds Health on the collider or an ancestor GameObject.
                Health target = candidate.GetComponentInParent<Health>();
                if (target == null || target == owner || target.IsDead || target.faction == owner.faction || hitTargets.Contains(target)) continue;
                Vector3 delta = candidate.bounds.center - origin;
                // BEGINNER NOTE: Project onto the horizontal plane so attack angle uses ground-facing direction.
                Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (flat.sqrMagnitude > 0.001f && Vector3.Angle(transform.forward, flat) > arcDegrees * 0.5f) continue;
                // BEGINNER NOTE: Skip the target when solid geometry blocks the line between the attacker and target.
                if (Physics.Linecast(origin, candidate.bounds.center, obstructionMask, QueryTriggerInteraction.Ignore)) continue;
                if (target.TakeDamage(damage)) hitTargets.Add(target);
            }
        }
        // BEGINNER NOTE: Draw debug shapes in the Scene view while selected; these are not visible in the built game.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 origin = transform.position + Vector3.up * strikeHeight;
            Gizmos.DrawWireSphere(origin, range);
            Gizmos.DrawRay(origin, transform.forward * range);
        }
    }
}
