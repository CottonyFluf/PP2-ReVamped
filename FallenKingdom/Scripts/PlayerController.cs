// BEGINNER NOTE: Handles walking, jumping, dodging and input for the player.
using UnityEngine;

namespace FallenKingdom
{
    [RequireComponent(typeof(CharacterController), typeof(Health), typeof(MeleeAttack))]
    public sealed class PlayerController : MonoBehaviour
    {
        // BEGINNER NOTE: Assign the orbit camera so movement follows the camera's horizontal facing direction.
        public OrbitCamera orbitCamera;
        [Min(0)] public float walkSpeed = 5f;
        [Min(0)] public float jumpHeight = 1.5f;
        public float gravity = -20f;
        [Min(0)] public float rotationSpeed = 720f;
        [Min(0)] public float dodgeSpeed = 11f;
        [Min(0.01f)] public float dodgeDuration = 0.25f;
        [Min(0)] public float dodgeCooldown = 1f;
        private CharacterController controller;
        private Health health;
        private MeleeAttack melee;
        // BEGINNER NOTE: Track falling speed, remaining dodge time and the next allowed dodge time.
        private float verticalSpeed, dodgeRemaining, nextDodge;
        private Vector3 dodgeDirection;
        private bool inputWasLocked;

        // BEGINNER NOTE: Cache the movement, health and attack components attached to this object.
        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            melee = GetComponent<MeleeAttack>();
        }
        // BEGINNER NOTE: Read input and update movement once per frame. Stop accepting movement if the player is defeated.
        private void Update()
        {
            if (health.IsDead) return;
            bool allow = orbitCamera == null || orbitCamera.GameplayInput;
            Vector2 input = allow ? PrototypeInput.Move : Vector2.zero;
            // BEGINNER NOTE: Build a rotation around the Y axis and rotate the input direction into camera-relative world
            // BEGINNER NOTE: space.
            Quaternion yaw = Quaternion.Euler(0f, orbitCamera != null ? orbitCamera.Yaw : 0f, 0f);
            Vector3 direction = yaw * new Vector3(input.x, 0f, input.y);
            bool grounded = controller.isGrounded;
            // BEGINNER NOTE: Use a small downward speed to stay in contact with the ground.
            if (grounded && verticalSpeed < 0f) verticalSpeed = -2f;
            // BEGINNER NOTE: Jump only while grounded and not dodging or attacking; calculate upward speed from jump height and
            // BEGINNER NOTE: gravity.
            if (allow && grounded && dodgeRemaining <= 0f && !melee.IsBusy && PrototypeInput.JumpDown)
                verticalSpeed = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);

            // BEGINNER NOTE: Start a dodge only when the cooldown has expired. Lock its direction and duration.
            if (allow && grounded && dodgeRemaining <= 0f && !melee.IsBusy && Time.time >= nextDodge && PrototypeInput.DodgeDown)
            {
                dodgeDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
                dodgeRemaining = dodgeDuration;
                nextDodge = Time.time + Mathf.Max(dodgeCooldown, dodgeDuration);
                transform.rotation = Quaternion.LookRotation(dodgeDirection);
            }
            // BEGINNER NOTE: The remaining timer determines whether the player is currently dodging.
            bool dodging = dodgeRemaining > 0f;
            if (!dodging && !melee.IsBusy && direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), rotationSpeed * Time.deltaTime);
            // Do not attack on the same click used to recapture the mouse.
            if (allow && inputWasLocked && !dodging && PrototypeInput.AttackDown)
                melee.TryAttack();
            inputWasLocked = allow;
            // BEGINNER NOTE: Multiply movement speeds by frame time so movement stays consistent at different frame rates.
            float dt = Time.deltaTime;
            float dodgeStep = Mathf.Min(dodgeRemaining, dt);
            Vector3 horizontal = dodging ? dodgeDirection * dodgeSpeed * dodgeStep : direction * walkSpeed * dt;
            // BEGINNER NOTE: Slow normal movement while an attack is in progress.
            if (melee.IsBusy && !dodging) horizontal *= 0.35f;
            dodgeRemaining = Mathf.Max(0f, dodgeRemaining - dt);
            verticalSpeed -= Mathf.Abs(gravity) * dt;
            // BEGINNER NOTE: Move using the CharacterController, then stop upward or downward velocity when a ceiling or ground
            // BEGINNER NOTE: is hit.
            CollisionFlags flags = controller.Move(horizontal + Vector3.up * verticalSpeed * dt);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
            if ((flags & CollisionFlags.Below) != 0 && verticalSpeed < 0f) verticalSpeed = -2f;
        }
    }
}
