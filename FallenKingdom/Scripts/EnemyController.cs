// BEGINNER NOTE: Basic state-based AI used by ordinary enemies and summoned sprouts.
using UnityEngine;

namespace FallenKingdom
{
    [RequireComponent(typeof(CharacterController), typeof(Health), typeof(MeleeAttack))]
    public sealed class EnemyController : MonoBehaviour
    {
        // BEGINNER NOTE: These names describe the basic enemy behavior states.
        public enum State { Idle, Chase, Windup, Recovery, Return, Dead }
        // BEGINNER NOTE: Assign the player Health component as the target. Detection and leash distances control pursuit.
        public Health target;
        [Min(0)] public float speed = 2.6f;
        [Min(0)] public float detectionRange = 7f;
        [Min(0)] public float leashRange = 11f;
        [Min(0)] public float attackDistance = 1.6f;
        [Min(0)] public float maxVerticalDifference = 1.2f;
        public float gravity = -20f;
        public State CurrentState { get; private set; }
        private CharacterController controller;
        private Health health;
        private MeleeAttack melee;
        private Vector3 home;
        private float verticalSpeed;
        private bool returning;
        // BEGINNER NOTE: Cache components and remember the spawn location as the enemy's home.
        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            melee = GetComponent<MeleeAttack>();
            home = transform.position;
        }
        // BEGINNER NOTE: Decide each frame whether to pursue, attack, return home or remain idle.
        private void Update()
        {
            if (health.IsDead)
            {
                CurrentState = State.Dead;
                return;
            }
            Vector3 movement = Vector3.zero;
            Vector3 toHome = Flat(home - transform.position);
            Vector3 toTarget = target != null ? target.transform.position - transform.position : Vector3.zero;
            Vector3 flatTarget = Flat(toTarget);
            bool valid = target != null && !target.IsDead;
            // BEGINNER NOTE: Detection requires a living target within horizontal range and vertical tolerance.
            bool near = valid && flatTarget.magnitude <= detectionRange && Mathf.Abs(toTarget.y) <= maxVerticalDifference;
            // BEGINNER NOTE: While melee is busy, report its current phase rather than starting another attack.
            if (melee.IsBusy)
                CurrentState = melee.CurrentPhase == MeleeAttack.Phase.Windup ? State.Windup : State.Recovery;
            else
            {
                // BEGINNER NOTE: | toHome|Return toward the original spawn point when the target is invalid or the leash limit is
                // BEGINNER NOTE: exceeded.
                if (!valid || toHome.magnitude > leashRange || (valid && Flat(target.transform.position - home).magnitude > leashRange))
                    returning = true;
                if (returning)
                {
                    if (toHome.magnitude <= 0.15f) { returning = false; CurrentState = State.Idle; }
                    else { CurrentState = State.Return; movement = StepToward(toHome); }
                }
                else if (near)
                {
                    Face(flatTarget);
                    if (flatTarget.magnitude <= attackDistance)
                    {
                        melee.TryAttack();
                        CurrentState = State.Windup;
                    }
                    else { CurrentState = State.Chase; movement = StepToward(flatTarget); }
                }
                else if (toHome.magnitude > 0.15f) { returning = true; CurrentState = State.Return; movement = StepToward(toHome); }
                else CurrentState = State.Idle;
            }
            if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed -= Mathf.Abs(gravity) * Time.deltaTime;
            CollisionFlags flags = controller.Move(movement + Vector3.up * verticalSpeed * Time.deltaTime);
            if ((flags & CollisionFlags.Below) != 0 && verticalSpeed < 0f) verticalSpeed = -2f;
        }
        // BEGINNER NOTE: Calculate a movement step in the requested direction using speed and frame time.
        private Vector3 StepToward(Vector3 direction)
        {
            Face(direction);
            return Vector3.ClampMagnitude(direction, speed * Time.deltaTime);
        }
        // BEGINNER NOTE: Turn toward the horizontal movement or attack direction.
        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction);
        }
        // BEGINNER NOTE: Remove the vertical component for ground-based navigation.
        private static Vector3 Flat(Vector3 value) => Vector3.ProjectOnPlane(value, Vector3.up);
    }
}
