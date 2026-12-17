// BEGINNER NOTE: Third-person camera controls and collision avoidance.
using UnityEngine;

namespace FallenKingdom
{
    [DefaultExecutionOrder(-100)]
    public sealed class OrbitCamera : MonoBehaviour
    {
        public Transform target;
        [Min(0.1f)] public float distance = 5f;
        public float targetHeight = 1.5f;
        [Min(0)] public float sensitivity = 1f;
        public float pitch = 18f;
        public LayerMask obstructionMask;
        [Min(0.01f)] public float collisionRadius = 0.2f;
        public float Yaw { get; private set; }
        public bool GameplayInput => Cursor.lockState == CursorLockMode.Locked;
        // BEGINNER NOTE: Unity calls Start before the first Update; initialize the camera here.
        private void Start()
        {
            Yaw = target != null ? target.eulerAngles.y : transform.eulerAngles.y;
            SetCursor(true);
        }
        // BEGINNER NOTE: Read mouse input and manage cursor locking and camera rotation.
        private void Update()
        {
            if (PrototypeInput.EscapeDown) SetCursor(false);
            if (!GameplayInput)
            {
                if (PrototypeInput.AttackDown && !PrototypeInput.EscapeDown) SetCursor(true);
                return;
            }
            Vector2 look = PrototypeInput.Look * sensitivity;
            Yaw = Mathf.Repeat(Yaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch - look.y, -25f, 65f);
        }
        // BEGINNER NOTE: LateUpdate runs after normal Update calls, so the camera can follow the player's new position.
        private void LateUpdate()
        {
            if (target == null) return;
            Vector3 pivot = target.position + Vector3.up * targetHeight;
            Quaternion rotation = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 backwards = rotation * Vector3.back;
            float actualDistance = distance;
            if (Physics.SphereCast(pivot, collisionRadius, backwards, out RaycastHit hit,
                distance, obstructionMask, QueryTriggerInteraction.Ignore))
                actualDistance = Mathf.Max(0.05f, hit.distance - 0.05f);
            transform.SetPositionAndRotation(pivot + backwards * actualDistance, rotation);
        }
        // BEGINNER NOTE: Switch the mouse between gameplay capture and free cursor movement.
        private static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
        // BEGINNER NOTE: Release the cursor if this camera script is disabled.
        private void OnDisable() => SetCursor(false);
    }
}
