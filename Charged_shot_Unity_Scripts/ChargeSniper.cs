// Imports Unity classes for components, physics, graphics, sound, and math.
using UnityEngine;

// Groups related scripts under one name and helps avoid class naming conflicts.
namespace FallenKingdom
{
    // Unity ensures a Health and AudioSource component are present on this GameObject.
    [RequireComponent(typeof(Health), typeof(AudioSource))]
    // Prevents adding multiple ChargeSniper components to the same GameObject.
    [DisallowMultipleComponent]
    // Controls the enemy's detection, aiming, charging, firing, and recovery.
    // MonoBehaviour lets Unity call lifecycle methods. Sealed prevents another class inheriting from this one.
    public sealed class ChargeSniper : MonoBehaviour
    {
        // An enum defines the possible behavior states: idle (no visible target), alert (sees target
        // but cannot charge), charging (preparing a shot), recovery (waiting), and dead.
        public enum State { Idle, Alert, Charging, Recovery, Dead }
        // Header groups public settings in the Unity Inspector. Min limits values entered there.
        [Header("Target and sight")]
        // Reference to the target's Health component. Assign a player target in the Inspector or from code.
        public Health target;
        // Optional Transform marking where projectiles should appear (for example, the weapon tip).
        public Transform muzzle;
        // Local-space offset for the sniper's eye position, relative to its own Transform.
        public Vector3 eyeOffset = new Vector3(0f, 1.4f, 0f);
        // Local-space offset for the aim point on the target (Vector3.up is 0, 1, 0).
        public Vector3 targetOffset = Vector3.up;
        // Maximum distance in Unity units at which the sniper can detect its target.
        [Min(0.1f)] public float sightRange = 18f;
        // Maximum distance at which the sniper can start charging, also limited by sightRange.
        [Min(0.1f)] public float chargeRange = 15f;
        // Selects which physics layers can block vision. ~0 means all layers by default.
        public LayerMask sightMask = ~0;
        // These settings control attack timing, damage, and projectile behavior.
        [Header("Attack")]
        // How many seconds the enemy charges before firing.
        [Min(0.1f)] public float chargeSeconds = 1.5f;
        // How many seconds must pass after a shot before the next charge can start.
        [Min(0f)] public float recoverySeconds = 1.2f;
        // Projectile movement speed in Unity units per second.
        [Min(0.1f)] public float projectileSpeed = 12f;
        // Health points removed from a player when a projectile hits.
        [Min(1)] public int damage = 20;
        // Radius used for the projectile's size and collision checks.
        [Min(0.02f)] public float projectileRadius = 0.10f;
        // Maximum time in seconds a projectile can exist without hitting something.
        [Min(0.1f)] public float projectileLifetime = 4f;
        // Controls which physics layers can be hit by projectiles; defaults to all layers.
        public LayerMask projectileMask = ~0;
        // These optional settings provide audio and visual feedback before an attack.
        [Header("Feedback (optional custom clips)")]
        // Custom sound played while charging. If not assigned, the script generates a tone.
        public AudioClip chargeClip;
        // Custom firing sound. A generated tone is used if no clip is assigned.
        public AudioClip fireClip;
        // The warning line starts orange and changes toward red as the charge completes.
        // Color values are red, green, and blue components from 0 to 1.
        public Color startColor = new Color(1f, 0.65f, 0.05f);
        public Color readyColor = Color.red;
        // A property other scripts can read, but only ChargeSniper can change (private set).
        public State CurrentState { get; private set; }
        // Returns true when any of the three combat states is active (|| means OR).
        public bool IsAggressive => CurrentState == State.Alert || CurrentState == State.Charging || CurrentState == State.Recovery;
        // While charging, return elapsed time divided by total charge time, limited to 0 through 1.
        // The ? : operator selects a value based on a condition; outside Charging this returns 0.
        public float ChargeProgress => CurrentState == State.Charging ? Mathf.Clamp01(elapsed / Mathf.Max(0.1f, chargeSeconds)) : 0f;

        // References and timers used internally. Private fields are not directly accessible to other classes.
        private Health self;
        // Plays the charging and firing sounds.
        private AudioSource audioSource;
        // Draws the warning line from the firing position to the target.
        private LineRenderer warning;
        // Stores the runtime-created line material for later cleanup.
        private Material warningMaterial;
        // Stores the fallback sound effects created at runtime.
        private AudioClip generatedCharge, generatedFire;
        // Elapsed is the charge time so far; recoveryLeft is the remaining cooldown in seconds.
        private float elapsed, recoveryLeft;
        // TransformPoint converts a local offset into a world-space position.
        private Vector3 Eye => transform.TransformPoint(eyeOffset);
        // Use the muzzle position if assigned; otherwise start slightly in front of the eye position.
        private Vector3 Origin => muzzle != null ? muzzle.position : Eye + transform.forward * 0.65f;
        // Calculate the current target point in world space. Use only when the target reference is valid.
        private Vector3 Aim => target.transform.TransformPoint(targetOffset);

        // Unity calls Awake when this component is initialized. Set up references, sound, and warning visuals.
        private void Awake()
        {
            // GetComponent finds components attached to this same GameObject.
            self = GetComponent<Health>();
            audioSource = GetComponent<AudioSource>();
            // Prevent automatic playback and looping; sounds are triggered by the attack logic.
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            // Use 3D sound (1 = fully spatial), so volume depends on the listener's distance.
            audioSource.spatialBlend = 1f;
            // Configure the distance where sound starts fading and the maximum distance setting.
            audioSource.minDistance = 2f;
            audioSource.maxDistance = Mathf.Max(25f, sightRange + 5f);
            // Use a linear distance-based volume falloff.
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            // Create a LineRenderer at runtime to show the player where the sniper is aiming.
            warning = gameObject.AddComponent<LineRenderer>();
            // Use world coordinates rather than positions relative to the sniper.
            warning.useWorldSpace = true;
            // Two points make a straight line. Cap vertices round the ends and width controls thickness.
            warning.positionCount = 2;
            warning.numCapVertices = 4;
            warning.widthMultiplier = 0.045f;
            // A shader controls how a material is rendered. Try a default shader and then a URP fallback.
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            // Only create and assign a material if Unity found a shader.
            if (shader != null)
            {
                warningMaterial = new Material(shader);
                warning.material = warningMaterial;
            }
            // Hide the warning line. It is shown only while charging.
            warning.enabled = false;
            // Generate fallback sounds only when the corresponding custom clips are missing.
            if (chargeClip == null) generatedCharge = MakeTone("Sniper charge", 1f, 380f, 1050f);
            if (fireClip == null) generatedFire = MakeTone("Sniper fire", 0.16f, 900f, 130f);
        }

        // Unity calls Update once per frame. These checks form a state machine that controls the attack.
        private void Update()
        {
            // Dead enemies cannot attack. Cancel the current behavior and return to end this frame.
            if (self.IsDead) { Cancel(State.Dead); return; }
            // Subtract time since the previous frame from the cooldown without letting it go below zero.
            recoveryLeft = Mathf.Max(0f, recoveryLeft - Time.deltaTime);
            // If the player cannot be seen, cancel the attack and switch to Idle (! means NOT).
            if (!CanSeeTarget()) { Cancel(State.Idle); return; }
            // Turn toward the player as long as the target is visible.
            FaceTarget();
            // Check the actual muzzle as well: no firing through a nearby wall.
            // Require both a close enough target AND an unobstructed path from the firing position.
            bool inChargeRange = Vector3.Distance(Eye, Aim) <= Mathf.Min(chargeRange, sightRange)
                                 && ClearSegment(Origin, Aim);
            // Stay Alert when the player is visible but the shot is not possible yet.
            if (!inChargeRange) { Cancel(State.Alert); return; }
            // Wait in Recovery until the cooldown reaches zero before beginning a new charge.
            if (recoveryLeft > 0f) { CurrentState = State.Recovery; return; }
            // If not already charging, begin a new charge and initialize its timer and feedback.
            if (CurrentState != State.Charging)
            {
                // Change state, reset the timer, and display the warning line.
                CurrentState = State.Charging;
                elapsed = 0f;
                warning.enabled = true;
                // Choose the custom clip if available, otherwise use the generated charge sound.
                audioSource.clip = chargeClip != null ? chargeClip : generatedCharge;
                // Adjust playback speed to try to fit the sound into the charge duration.
                audioSource.pitch = audioSource.clip.length / Mathf.Max(0.1f, chargeSeconds);
                // Unity supports pitch up to 3; custom clips should match the charge duration closely.
                audioSource.pitch = Mathf.Clamp(audioSource.pitch, 0.01f, 3f);
                // Play the charge sound, draw the initial warning, and finish this frame.
                audioSource.Play();
                UpdateWarning();
                return;
            }
            // For an ongoing charge, add frame time to the timer and update the warning appearance.
            elapsed += Time.deltaTime;
            UpdateWarning();
            // Do not fire until enough charge time has passed.
            if (elapsed < Mathf.Max(0.1f, chargeSeconds)) return;
            // Visibility is checked again at release; the target's current position is sampled once.
            if (!CanSeeTarget() || !ClearSegment(Origin, Aim)) { Cancel(State.Idle); return; }
            // Calculate a unit-length direction toward the current aim point. The projectile will travel
            // in this direction rather than continue tracking the target after release.
            Vector3 direction = (Aim - Origin).normalized;
            // Cancel if the direction is too small to be usable (for example, matching positions).
            if (direction.sqrMagnitude < 0.01f) { Cancel(State.Alert); return; }
            // Call the static Spawn method in the other script with the firing position and attack settings.
            SniperProjectile.Spawn(Origin, direction, projectileSpeed, projectileRadius,
                projectileLifetime, damage, self, projectileMask);
            // Stop the charge feedback, switch to Recovery, and start the cooldown timer.
            Cancel(State.Recovery);
            recoveryLeft = Mathf.Max(0f, recoverySeconds);
            // Reset playback speed to normal and play the firing sound once.
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(fireClip != null ? fireClip : generatedFire);
        }

        // Returns whether a valid player target is alive, within sight range, and unobstructed.
        public bool CanSeeTarget()
        {
            // Reject a missing target, a dead target, or a target that is not on the Player team.
            // The OR checks short-circuit, so a missing target is never dereferenced.
            if (target == null || target.IsDead || target.faction != Faction.Player) return false;
            // Reject targets beyond the maximum sight range.
            if (Vector3.Distance(Eye, Aim) > sightRange) return false;
            // Check the path from the sniper's eyes to the target point for obstacles.
            return ClearSegment(Eye, Aim);
        }

        // Returns true if the straight path between two world-space points is clear.
        private bool ClearSegment(Vector3 from, Vector3 to)
        {
            // Subtract the start from the end to get a direction vector and use magnitude for its length.
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            // Treat nearly identical positions as clear, avoiding division by a very small number.
            if (distance < 0.001f) return true;
            // A raycast checks a straight line through the physics scene. RaycastAll returns every hit
            // within the distance on selected layers. Trigger colliders are ignored.
            foreach (RaycastHit hit in Physics.RaycastAll(from, delta / distance, distance,
                         sightMask, QueryTriggerInteraction.Ignore))
            {
                // Get the Transform of the collider that the ray hit.
                Transform t = hit.collider.transform;
                // Ignore the sniper's own colliders and its child objects; continue skips to the next hit.
                if (t == transform || t.IsChildOf(transform)) continue;
                // Ignore colliders belonging to the intended target, including child hitboxes.
                if (hit.collider.GetComponentInParent<Health>() == target) continue;
                // Any other collider returned by the raycast blocks this path.
                return false;
            }
            // No blocking collider was found, so the path is clear.
            return true;
        }

        // Rotate the sniper toward its target without tilting up or down.
        private void FaceTarget()
        {
            // Project the direction onto the horizontal plane, removing the vertical component.
            Vector3 flat = Vector3.ProjectOnPlane(Aim - transform.position, Vector3.up);
            // Only rotate if the flattened direction is large enough. LookRotation creates the rotation.
            if (flat.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(flat);
        }

        // Update the warning line so the player can see the charge building and where the shot is aimed.
        private void UpdateWarning()
        {
            // Get the charge completion fraction (0 = start, 1 = fully charged).
            float progress = ChargeProgress;
            // Lerp interpolates between the start and ready colors based on progress.
            Color color = Color.Lerp(startColor, readyColor, progress);
            // Give both ends of the line the same current color.
            warning.startColor = warning.endColor = color;
            // Gradually increase the line thickness as the charge gets closer to completion.
            warning.widthMultiplier = Mathf.Lerp(0.035f, 0.12f, progress);
            // Set the two endpoints to the firing position and the current target point.
            warning.SetPosition(0, Origin);
            warning.SetPosition(1, Aim);
        }

        // Reset the charging feedback and transition to the requested next state.
        private void Cancel(State next)
        {
            // Stop the charging sound if a charge is in progress.
            if (CurrentState == State.Charging) audioSource.Stop();
            // Reset charge progress.
            elapsed = 0f;
            // Hide the warning line when the charge ends or is interrupted.
            warning.enabled = false;
            // Store the new behavior state.
            CurrentState = next;
        }

        // Unity calls OnDisable when the component or its GameObject is disabled.
        private void OnDisable()
        {
            // If the warning has been initialized, hide it and reset the attack state to Idle.
            if (warning != null) Cancel(State.Idle);
        }

        // Unity calls OnDestroy when this component is destroyed. Clean up resources created by this script.
        private void OnDestroy()
        {
            // Destroy the generated material and fallback audio clips if they exist.
            // Custom clips assigned in the Inspector are not destroyed here.
            if (warningMaterial != null) Destroy(warningMaterial);
            if (generatedCharge != null) Destroy(generatedCharge);
            if (generatedFire != null) Destroy(generatedFire);
        }

        // Creates an audio clip from a sine wave instead of requiring an imported sound file.
        // The frequency changes from low to high (in hertz) over the requested duration (in seconds).
        private static AudioClip MakeTone(string name, float seconds, float low, float high)
        {
            // The sample rate is 22,050 audio samples per second. Const means the value cannot change.
            const int rate = 22050;
            // Calculate the total number of samples, rounding up to a whole number.
            int length = Mathf.CeilToInt(seconds * rate);
            // An array stores the individual audio sample values.
            float[] samples = new float[length];
            // Tracks the current angle of the sine wave so the tone changes smoothly.
            float phase = 0f;
            // Loop over every sample index, starting at 0 and ending at length - 1.
            for (int i = 0; i < length; i++)
            {
                // Convert the index to a fraction from 0 to 1. Casting to float avoids integer division.
                float t = (float)i / (length - 1);
                // Advance the wave angle based on the interpolated frequency and sample rate.
                phase += 2f * Mathf.PI * Mathf.Lerp(low, high, t) / rate;
                // Fade the sound in and out by changing its amplitude near the start and end.
                // This reduces abrupt clicks when the sound starts or stops.
                float envelope = Mathf.Min(1f, t * 35f) * Mathf.Min(1f, (1f - t) * 25f);
                // Generate the sine wave sample, multiply by the fade envelope, and scale the volume to 0.22.
                samples[i] = 0.22f * Mathf.Sin(phase) * envelope;
            }
            // Create a mono (one-channel), non-streaming Unity AudioClip using the sample count and rate.
            AudioClip clip = AudioClip.Create(name, length, 1, rate, false);
            // Copy the generated samples into the clip, beginning at index zero.
            clip.SetData(samples, 0);
            // Return the finished clip so the caller can store and play it.
            return clip;
        }
    }
}
