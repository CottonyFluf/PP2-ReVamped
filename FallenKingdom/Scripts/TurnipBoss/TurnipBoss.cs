// BEGINNER NOTE: Main boss behavior. Start reading at Pattern(), then follow BurrowPattern(), ChargePattern() and SummonPattern().
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FallenKingdom
{
    // Flat-arena prototype. The attack order never depends on the player's position or health.
    [RequireComponent(typeof(Health), typeof(CharacterController), typeof(AudioSource))]
    [DisallowMultipleComponent]
    public sealed class TurnipBoss : MonoBehaviour
    {
        // BEGINNER NOTE: An enum is a named set of possible states. The boss can be in only one of these states at a time.
        public enum State { Idle, BurrowTell, Underground, EruptionTell, Erupt, ChargeTell,
            Charge, Grab, Slam, Throw, ScreamTell, Scream, Summon, Recovery, Dead }
        // BEGINNER NOTE: Public fields appear in the Inspector. Drag scene objects into these reference fields to connect
        // BEGINNER NOTE: them to the boss.
        [Header("References")]
        public Health player;
        public Transform arenaCenter;
        public GameObject body;
        public Renderer bodyRenderer;
        // BEGINNER NOTE: These numbers describe the distance from the center to each edge of the arena, not the full width.
        [Header("Flat arena (world-space half extents, meters)")]
        public Vector2 arenaHalfSize = new Vector2(8f, 8f);
        [Min(0.1f)] public float edgeMargin = 1.2f;
        // BEGINNER NOTE: All timing values are in seconds and distances are in Unity world units. Min prevents invalid
        // BEGINNER NOTE: small Inspector values.
        [Header("State 1: Burrow")]
        [Min(0.1f)] public float burrowTell = 1f;
        [Min(0.1f)] public float undergroundTime = 3.5f;
        [Min(0.1f)] public float undergroundSpeed = 4f;
        [Min(0.1f)] public float eruptionTell = 1f;
        [Min(0.1f)] public float eruptionRadius = 2.2f;
        [Min(1)] public int eruptionDamage = 20;
        // BEGINNER NOTE: The boss charges along a locked direction; these settings control how far it travels and how the
        // BEGINNER NOTE: grab behaves.
        [Header("State 2: Charge, grab, slam, throw")]
        [Min(0.1f)] public float chargeTell = 1.2f;
        [Min(0.1f)] public float chargeSpeed = 8f;
        [Min(0.1f)] public float chargeDistance = 12f;
        [Min(0.1f)] public float grabRange = 1.65f;
        [Min(0.1f)] public float grabHeightTolerance = 1.5f;
        [Min(0.1f)] public float grabTell = 0.65f;
        [Min(0.1f)] public float slamPause = 0.45f;
        [Min(1)] public int slamDamage = 30;
        [Min(0.1f)] public float throwSpeed = 7f;
        [Min(0.1f)] public float throwUpSpeed = 4f;
        [Min(0.1f)] public float throwDuration = 0.8f;
        // BEGINNER NOTE: Summons are extra enemies. The living limit prevents the repeating fight from filling the arena
        // BEGINNER NOTE: indefinitely.
        [Header("State 3: Scream and summon")]
        [Min(0.1f)] public float screamTell = 1.3f;
        [Min(0.1f)] public float screamDuration = 0.7f;
        [Min(1)] public int enemiesPerScream = 3;
        [Min(1)] public int maxLivingSummons = 6;
        [Min(0.1f)] public float spawnHeight = 5f;
        [Min(0.1f)] public float spawnWarning = 0.75f;
        [Min(0.1f)] public float dropDuration = 0.65f;
        // BEGINNER NOTE: Recovery is the pause between attacks. Players can use this time to deal damage.
        [Header("General")]
        [Min(0.1f)] public float recoveryTime = 1.1f;
        public bool showDebugHUD = true;
        // BEGINNER NOTE: A property with a private setter can be read by other scripts, but only this class can change it.
        public State CurrentState { get; private set; }
        public int CompletedCycles { get; private set; }
        // BEGINNER NOTE: Remove defeated enemies before counting the ones still alive.
        public int LivingSummons { get { PruneSummons(); return summons.Count; } }
        // BEGINNER NOTE: Private fields store information used internally, including references to other Unity components.
        private Health health;
        private CharacterController controller;
        private AudioSource audioSource;
        private Vector3 center;
        // BEGINNER NOTE: A Coroutine is a sequence that can pause and resume across frames instead of finishing all at
        // BEGINNER NOTE: once.
        private Coroutine loop;
        private Quaternion originalBodyRotation;
        private Vector3 originalBodyPosition;
        private GameObject hump;
        private LineRenderer ring;
        private Material ringMaterial;
        private MaterialPropertyBlock colors;
        private AudioClip warningClip, impactClip, screamClip;
        // BEGINNER NOTE: A List can grow and shrink as enemies spawn or die. readonly prevents replacing the list itself.
        private readonly List<TurnipSummon> summons = new List<TurnipSummon>();
        private TurnipGrabTarget held;
        private readonly Color normal = new Color(0.67f, 0.23f, 0.48f);
        private readonly Color warn = new Color(1f, 0.62f, 0.08f);
        private readonly Color danger = new Color(1f, 0.15f, 0.12f);
        // BEGINNER NOTE: These expression-bodied properties return true only while the relevant actor is alive and ready.
        private bool Ready => health != null && !health.IsDead && isActiveAndEnabled;
        private bool PlayerAlive => player != null && !player.IsDead;
        private float GroundY => center.y;

        // BEGINNER NOTE: Unity calls Awake when the component is initialized. Cache components and create the prototype
        // BEGINNER NOTE: feedback here.
        private void Awake()
        {
            health = GetComponent<Health>();
            controller = GetComponent<CharacterController>();
            audioSource = GetComponent<AudioSource>();
            // BEGINNER NOTE: Mark the boss as an enemy so the shared melee system allows player attacks to hurt it.
            health.faction = Faction.Enemy;
            // BEGINNER NOTE: The ternary operator chooses the assigned arena center, or the boss position if none was assigned.
            center = arenaCenter != null ? arenaCenter.position : transform.position;
            colors = new MaterialPropertyBlock();
            if (body != null) { originalBodyRotation = body.transform.localRotation; originalBodyPosition = body.transform.localPosition; }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.65f;
            audioSource.minDistance = 3f;
            audioSource.maxDistance = 35f;
            // BEGINNER NOTE: Generate temporary sound effects in code, so the prototype does not need imported audio files.
            warningClip = MakeTone("Turnip warning", 260f, 580f, 0.25f);
            impactClip = MakeTone("Turnip impact", 130f, 50f, 0.22f);
            screamClip = MakeTone("Turnip scream", 500f, 850f, 0.65f);
            BuildFeedback();
        }
        // BEGINNER NOTE: Subscribe to the death event and start the repeating pattern whenever this component is enabled.
        private void OnEnable()
        {
            health.Died += OnDeath;
            if (loop == null) loop = StartCoroutine(Pattern());
        }
        // BEGINNER NOTE: Unsubscribe from events and clean up when the boss is disabled, so no player stays trapped.
        private void OnDisable()
        {
            if (health != null) health.Died -= OnDeath;
            StopPattern();
            ClearSummons();
            if (health != null && !health.IsDead) SetAboveGround(true);
        }
        // BEGINNER NOTE: Destroy the material and clips created at runtime when the boss object is removed.
        private void OnDestroy()
        {
            if (ringMaterial != null) Destroy(ringMaterial);
            if (warningClip != null) Destroy(warningClip);
            if (impactClip != null) Destroy(impactClip);
            if (screamClip != null) Destroy(screamClip);
        }
        // BEGINNER NOTE: The Health component raises Died at zero HP. Stop attacks and disable movement at that moment.
        private void OnDeath()
        {
            StopPattern();
            CurrentState = State.Dead;
            SetAboveGround(true);
            controller.enabled = false;
            Paint(bodyRenderer, Color.gray);
            // Clear remaining adds when the encounter is defeated.
            ClearSummons();
        }
        // BEGINNER NOTE: Remove all tracked summoned enemies, then empty the list.
        private void ClearSummons()
        {
            foreach (TurnipSummon add in summons) if (add != null) Destroy(add.gameObject);
            summons.Clear();
        }
        // BEGINNER NOTE: Stop the coroutine and reset temporary effects and player capture. This also handles interruptions
        // BEGINNER NOTE: mid-attack.
        private void StopPattern()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null;
            ReleasePlayer();
            if (ring != null) ring.enabled = false;
            if (hump != null) hump.SetActive(false);
            if (audioSource != null) audioSource.Stop();
            if (body != null) { body.transform.localRotation = originalBodyRotation; body.transform.localPosition = originalBodyPosition; }
        }
        // BEGINNER NOTE: This is the main boss loop. IEnumerator allows yield statements, which tell Unity when to resume
        // BEGINNER NOTE: the coroutine.
        private IEnumerator Pattern()
        {
            // Allow scene actors to finish Awake before using their health/controllers.
            yield return null;
            if (!Ready) { loop = null; yield break; }
            CurrentState = State.Idle;
            yield return new WaitForSeconds(recoveryTime);
            // BEGINNER NOTE: Repeat the same three attacks and recovery breaks for as long as the boss remains alive and
            // BEGINNER NOTE: active.
            while (Ready)
            {
                // BEGINNER NOTE: Yielding another IEnumerator waits for that entire attack routine to finish before continuing.
                yield return BurrowPattern();
                yield return Recover();
                yield return ChargePattern();
                yield return Recover();
                yield return SummonPattern();
                yield return Recover();
                // BEGINNER NOTE: The ++ operator adds one after a complete set of three attacks.
                CompletedCycles++;
            }
            loop = null;
        }
        // BEGINNER NOTE: Attack 1: warn the player, hide the boss, move underground, warn again, then erupt.
        private IEnumerator BurrowPattern()
        {
            Tell(State.BurrowTell, transform.position, 1.5f);
            // BEGINNER NOTE: Pause the coroutine for the warning duration without freezing the rest of the game.
            yield return new WaitForSeconds(burrowTell);
            HideRing();
            CurrentState = State.Underground;
            // BEGINNER NOTE: Hide the body and disable the movement collider. The dirt hump replaces the visible body.
            SetAboveGround(false);
            float elapsed = 0f;
            // BEGINNER NOTE: Choose a random target point within the arena, independent of player position.
            Vector3 waypoint = RandomPoint();
            while (elapsed < undergroundTime)
            {
                // BEGINNER NOTE: deltaTime is the time since the last frame. Clamp it so this movement does not exceed the intended
                // BEGINNER NOTE: duration.
                float dt = Mathf.Min(Time.deltaTime, undergroundTime - elapsed);
                // BEGINNER NOTE: When close enough to a waypoint, choose another. sqrMagnitude compares squared distance without a
                // BEGINNER NOTE: square root.
                if (Flat(waypoint - transform.position).sqrMagnitude < 0.09f) waypoint = RandomPoint();
                // BEGINNER NOTE: Move toward the chosen waypoint by speed multiplied by elapsed seconds for frame-rate-independent
                // BEGINNER NOTE: motion.
                transform.position = Vector3.MoveTowards(transform.position, waypoint, undergroundSpeed * dt);
                elapsed += dt;
                yield return null;
            }
            // The warning marks the fixed eruption location; no tracking after this point.
            Tell(State.EruptionTell, transform.position, eruptionRadius);
            yield return new WaitForSeconds(eruptionTell);
            CurrentState = State.Erupt;
            SetAboveGround(true);
            Paint(bodyRenderer, danger);
            Play(impactClip);
            // BEGINNER NOTE: Damage is applied once, at eruption, only if the living player is within the danger area.
            if (PlayerAlive && InsideEruption()) player.TakeDamage(eruptionDamage);
            // An expanding ground shockwave and a fast upward pop indicate the eruption.
            float pop = 0f;
            while (pop < 0.3f)
            {
                pop = Mathf.Min(0.3f, pop + Time.deltaTime);
                // BEGINNER NOTE: Convert elapsed time into a 0-to-1 progress value for the visual animation.
                float fraction = pop / 0.3f;
                if (body != null) body.transform.localPosition = originalBodyPosition + Vector3.up * Mathf.Sin(fraction * Mathf.PI) * 0.75f;
                DrawRing(transform.position, Mathf.Lerp(0.3f, eruptionRadius, fraction), danger);
                yield return null;
            }
            if (body != null) body.transform.localPosition = originalBodyPosition;
            HideRing();
        }
        // BEGINNER NOTE: Check both horizontal distance and vertical height, allowing a sufficiently high jump to avoid the
        // BEGINNER NOTE: blast.
        private bool InsideEruption()
        {
            // Player root is at feet in the starter controller. Jumping above the blast can evade it.
            return Flat(player.transform.position - transform.position).magnitude <= eruptionRadius &&
                Mathf.Abs(player.transform.position.y - GroundY) <= 1.6f;
        }
        // BEGINNER NOTE: Attack 2: aim once, warn along that path, then run straight ahead and attempt a grab.
        private IEnumerator ChargePattern()
        {
            // Only this attack reads player position; lock a direction once, before the tell.
            Vector3 aim = PlayerAlive ? Flat(player.transform.position - transform.position) : Flat(center - transform.position);
            // BEGINNER NOTE: normalized keeps the direction but makes its length one; this prevents aim distance from affecting
            // BEGINNER NOTE: speed.
            Vector3 direction = aim.sqrMagnitude > 0.001f ? aim.normalized : Flat(transform.forward).normalized;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
            // BEGINNER NOTE: Rotate the boss to face the chosen direction before showing its warning.
            transform.rotation = Quaternion.LookRotation(direction);
            CurrentState = State.ChargeTell;
            Paint(bodyRenderer, warn);
            Play(warningClip);
            DrawChargePath(direction);
            yield return new WaitForSeconds(chargeTell);
            HideRing();
            CurrentState = State.Charge;
            Paint(bodyRenderer, danger);
            // BEGINNER NOTE: Limit the charge to the allowed distance or the arena boundary, whichever is closer.
            float remaining = DistanceToEdge(transform.position, direction);
            // BEGINNER NOTE: Move a small distance each frame until the charge ends or the player is captured.
            while (remaining > 0.001f)
            {
                // BEGINNER NOTE: Check for a successful grab. If captured, run the grab routine and exit the charge early.
                if (TryGrab(direction)) { yield return GrabPattern(direction); yield break; }
                float step = Mathf.Min(remaining, chargeSpeed * Time.deltaTime);
                Vector3 before = transform.position;
                Vector3 move = direction * step;
                if (move.sqrMagnitude < 0.000001f && step > 0f) break;
                // BEGINNER NOTE: CharacterController.Move respects collisions, unlike setting transform.position directly. It
                // BEGINNER NOTE: returns collision flags.
                CollisionFlags flags = controller.Move(move + Vector3.down * 2f * Time.deltaTime);
                remaining -= step;
                // BEGINNER NOTE: Check for a successful grab. If captured, run the grab routine and exit the charge early.
                if (TryGrab(direction)) { yield return GrabPattern(direction); yield break; }
                // BEGINNER NOTE: The bitwise AND checks whether a side collision occurred; stop if a wall is blocking the charge.
                if ((flags & CollisionFlags.Sides) != 0 && Flat(transform.position - before).magnitude < step * 0.3f) break;
                yield return null;
            }
        }
        // BEGINNER NOTE: Check that the player is alive, nearby, within height tolerance, in front, and not blocked by
        // BEGINNER NOTE: geometry.
        private bool TryGrab(Vector3 direction)
        {
            if (!PlayerAlive || Mathf.Abs(player.transform.position.y - transform.position.y) > grabHeightTolerance) return false;
            // BEGINNER NOTE: Find the horizontal vector from the boss to the player. Dot compares this direction with the
            // BEGINNER NOTE: charge direction.
            Vector3 delta = Flat(player.transform.position - transform.position);
            if (delta.magnitude > grabRange || (delta.sqrMagnitude > 0.001f && Vector3.Dot(direction, delta.normalized) < 0.15f)) return false;
            // A player behind solid geometry must not be grabbed. Ignore the actor layer in the demo.
            Vector3 from = transform.position + Vector3.up;
            Vector3 to = player.transform.position + Vector3.up;
            // BEGINNER NOTE: Cast a line toward the player and examine every collider it crosses. Geometry or other actors can
            // BEGINNER NOTE: block a grab.
            foreach (RaycastHit hit in Physics.RaycastAll(from, (to - from).normalized, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                Health actor = hit.collider.GetComponentInParent<Health>();
                if (actor != health && actor != player) return false;
            }
            // BEGINNER NOTE: Find the player's grab adapter, adding it if needed so normal controls can be temporarily
            // BEGINNER NOTE: suspended.
            TurnipGrabTarget capture = player.GetComponent<TurnipGrabTarget>();
            if (capture == null) capture = player.gameObject.AddComponent<TurnipGrabTarget>();
            if (!capture.TryAcquire(this)) return false;
            held = capture;
            return true;
        }
        // BEGINNER NOTE: Once captured, lift the player, slam them to the ground, deal damage, and then throw them away.
        private IEnumerator GrabPattern(Vector3 direction)
        {
            CurrentState = State.Grab;
            Paint(bodyRenderer, warn);
            Play(warningClip);
            // Lift just in front of the boss; the target uses collision-aware CharacterController.Move.
            Vector3 grip = ClampPoint(transform.position + direction * 1.4f) + Vector3.up * 1.4f;
            // BEGINNER NOTE: Move the grabbed player smoothly toward the grip position during the warning.
            yield return MoveHeld(grip, grabTell);
            // BEGINNER NOTE: Abort safely if the player dies, is released, or is otherwise no longer held by this boss.
            if (!StillHolding()) { ReleasePlayer(); yield break; }
            CurrentState = State.Slam;
            Vector3 ground = ClampPoint(transform.position + direction * 1.4f);
            yield return MoveHeld(ground, 0.18f);
            // BEGINNER NOTE: Abort safely if the player dies, is released, or is otherwise no longer held by this boss.
            if (!StillHolding()) { ReleasePlayer(); yield break; }
            Play(impactClip);
            Paint(bodyRenderer, danger);
            // BEGINNER NOTE: Apply slam damage through the same Health component used by ordinary attacks.
            player.TakeDamage(slamDamage);
            yield return new WaitForSeconds(slamPause);
            // BEGINNER NOTE: Abort safely if the player dies, is released, or is otherwise no longer held by this boss.
            if (!StillHolding()) { ReleasePlayer(); yield break; }
            // A separate throw tell before control is returned.
            CurrentState = State.Throw;
            Paint(bodyRenderer, warn);
            Play(warningClip);
            yield return new WaitForSeconds(0.25f);
            float t = 0f;
            // BEGINNER NOTE: Start with upward velocity, then reduce it each frame to simulate falling under gravity.
            float velocity = throwUpSpeed;
            while (t < throwDuration && StillHolding())
            {
                float dt = Mathf.Min(Time.deltaTime, throwDuration - t);
                Vector3 p = held.transform.position;
                Vector3 destination = ClampPoint(p + direction * throwSpeed * dt);
                // BEGINNER NOTE: Keep the throw above ground level while applying vertical motion.
                destination.y = Mathf.Max(GroundY, p.y + velocity * dt);
                held.MoveTo(destination);
                // BEGINNER NOTE: Reduce vertical speed over time: the player rises, slows, then falls.
                velocity -= 20f * dt;
                t += dt;
                yield return null;
            }
            ReleasePlayer();
        }
        // BEGINNER NOTE: Lerp interpolates between two positions using a fraction from zero to one. This produces a smooth
        // BEGINNER NOTE: timed lift or slam.
        private IEnumerator MoveHeld(Vector3 destination, float duration)
        {
            // BEGINNER NOTE: Abort safely if the player dies, is released, or is otherwise no longer held by this boss.
            if (!StillHolding()) yield break;
            Vector3 start = held.transform.position;
            float elapsed = 0f;
            while (elapsed < duration && StillHolding())
            {
                elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
                held.MoveTo(Vector3.Lerp(start, destination, elapsed / duration));
                yield return null;
            }
        }
        // BEGINNER NOTE: Continue only if this boss still owns the grab and the player is alive.
        private bool StillHolding() => held != null && held.IsHeldBy(this) && PlayerAlive;
        // BEGINNER NOTE: Ask the adapter to restore the player's original control state and forget the captured reference.
        private void ReleasePlayer()
        {
            if (held != null) held.Release(this);
            held = null;
        }
        // BEGINNER NOTE: Attack 3: warn, scream, and create enemies above random landing spots.
        private IEnumerator SummonPattern()
        {
            Tell(State.ScreamTell, transform.position, 1.8f);
            yield return new WaitForSeconds(screamTell);
            HideRing();
            CurrentState = State.Scream;
            Paint(bodyRenderer, danger);
            Play(screamClip);
            // Placeholder head/body tilt, replaced by a scream animation in production.
            // BEGINNER NOTE: Store the original model rotation so the temporary scream tilt can be undone.
            Quaternion original = body != null ? body.transform.localRotation : Quaternion.identity;
            if (body != null) body.transform.localRotation = original * Quaternion.Euler(-25f, 0f, 0f);
            yield return new WaitForSeconds(screamDuration);
            if (body != null) body.transform.localRotation = original;
            CurrentState = State.Summon;
            PruneSummons();
            // BEGINNER NOTE: Spawn no more than the number requested or the remaining capacity, whichever is smaller.
            int count = Mathf.Min(enemiesPerScream, Mathf.Max(0, maxLivingSummons - summons.Count));
            // BEGINNER NOTE: Run the spawn instructions once per new enemy.
            for (int i = 0; i < count; i++)
            {
                Vector3 spot = RandomPoint();
                // BEGINNER NOTE: Try up to twelve replacement points if the chosen spot is too close to the boss.
                for (int j = 0; j < 12 && Flat(spot - transform.position).magnitude < 2.5f; j++) spot = RandomPoint();
                // BEGINNER NOTE: Create the falling enemy and remember it so future waves respect the summon limit.
                TurnipSummon add = TurnipSummon.Create(spot, spawnHeight, spawnWarning, dropDuration, player, gameObject.layer);
                summons.Add(add);
            }
            // Show the landing warnings and falling enemies before the next pattern begins.
            yield return new WaitForSeconds(spawnWarning + dropDuration);
        }
        // BEGINNER NOTE: Return to normal color and pause before the next attack, giving the player a chance to retaliate.
        private IEnumerator Recover()
        {
            CurrentState = State.Recovery;
            HideRing();
            Paint(bodyRenderer, normal);
            yield return new WaitForSeconds(recoveryTime);
        }
        // BEGINNER NOTE: Remove missing or defeated enemies from the tracking list. The lambda add => ... is a short test
        // BEGINNER NOTE: for each entry.
        private void PruneSummons()
        {
            summons.RemoveAll(add => add == null || add.IsDefeated);
        }
        // BEGINNER NOTE: Choose random X and Z coordinates around the center, then clamp them to the usable area.
        private Vector3 RandomPoint() => ClampPoint(center + new Vector3(
            Random.Range(-arenaHalfSize.x, arenaHalfSize.x), 0f, Random.Range(-arenaHalfSize.y, arenaHalfSize.y)));
        // BEGINNER NOTE: Mathf.Clamp restricts each coordinate between a minimum and maximum. Y stays at ground height.
        private Vector3 ClampPoint(Vector3 point)
        {
            float x = Mathf.Max(0f, arenaHalfSize.x - edgeMargin);
            float z = Mathf.Max(0f, arenaHalfSize.y - edgeMargin);
            return new Vector3(Mathf.Clamp(point.x, center.x - x, center.x + x), GroundY,
                Mathf.Clamp(point.z, center.z - z, center.z + z));
        }
        // BEGINNER NOTE: Find how far a straight charge can travel before reaching an X or Z boundary.
        private float DistanceToEdge(Vector3 start, Vector3 direction)
        {
            Vector3 min = ClampPoint(center - new Vector3(arenaHalfSize.x, 0f, arenaHalfSize.y));
            Vector3 max = ClampPoint(center + new Vector3(arenaHalfSize.x, 0f, arenaHalfSize.y));
            float distance = chargeDistance;
            if (direction.x > 0.0001f) distance = Mathf.Min(distance, (max.x - start.x) / direction.x);
            else if (direction.x < -0.0001f) distance = Mathf.Min(distance, (min.x - start.x) / direction.x);
            if (direction.z > 0.0001f) distance = Mathf.Min(distance, (max.z - start.z) / direction.z);
            else if (direction.z < -0.0001f) distance = Mathf.Min(distance, (min.z - start.z) / direction.z);
            return Mathf.Max(0f, distance);
        }
        // BEGINNER NOTE: Ignore vertical height by replacing Y with zero; this is useful for ground movement and distance
        // BEGINNER NOTE: checks.
        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);
        // BEGINNER NOTE: Switch between the visible body with collision and the underground dirt hump without collision.
        private void SetAboveGround(bool above)
        {
            if (body != null) body.SetActive(above);
            if (controller != null) controller.enabled = above;
            if (hump != null) hump.SetActive(!above);
        }
        // BEGINNER NOTE: A tell is a warning that gives the player time to react. Set the state, color, sound and warning
        // BEGINNER NOTE: shape together.
        private void Tell(State state, Vector3 position, float radius)
        {
            CurrentState = state;
            Paint(bodyRenderer, warn);
            Play(warningClip);
            DrawRing(position, radius, warn);
        }
        // BEGINNER NOTE: A LineRenderer draws a circle using 64 points. Sine and cosine calculate positions around the
        // BEGINNER NOTE: circle.
        private void DrawRing(Vector3 position, float radius, Color color)
        {
            if (ring == null) return;
            ring.startColor = ring.endColor = color;
            ring.loop = true;
            ring.positionCount = 64;
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI * 2f / 64f;
                ring.SetPosition(i, new Vector3(position.x + Mathf.Cos(angle) * radius, GroundY + 0.06f,
                    position.z + Mathf.Sin(angle) * radius));
            }
            ring.enabled = true;
        }
        // BEGINNER NOTE: Reuse the LineRenderer as a straight line showing the locked charge path instead of a ring.
        private void DrawChargePath(Vector3 direction)
        {
            if (ring == null) return;
            Vector3 start = transform.position;
            Vector3 end = start + direction * DistanceToEdge(start, direction);
            ring.startColor = ring.endColor = warn;
            ring.loop = false;
            ring.positionCount = 2;
            ring.SetPosition(0, new Vector3(start.x, GroundY + 0.06f, start.z));
            ring.SetPosition(1, new Vector3(end.x, GroundY + 0.06f, end.z));
            ring.enabled = true;
        }
        // BEGINNER NOTE: Turn off the warning line without deleting it so it can be reused for the next attack.
        private void HideRing() { if (ring != null) ring.enabled = false; }
        // BEGINNER NOTE: Create a dirt hump and LineRenderer using built-in Unity primitives and a simple material.
        private void BuildFeedback()
        {
            hump = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hump.name = "Moving dirt hump";
            hump.GetComponent<Collider>().enabled = false;
            Destroy(hump.GetComponent<Collider>());
            // BEGINNER NOTE: Parent the hump to the boss so it automatically follows underground movement.
            hump.transform.SetParent(transform, false);
            hump.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            hump.transform.localScale = new Vector3(1.8f, 0.55f, 1.8f);
            Paint(hump.GetComponent<Renderer>(), new Color(0.36f, 0.2f, 0.09f));
            hump.SetActive(false);
            var warning = new GameObject("Attack warning line");
            warning.transform.SetParent(transform, false);
            ring = warning.AddComponent<LineRenderer>();
            // BEGINNER NOTE: World-space points stay at absolute scene positions rather than moving with the boss's transform.
            ring.useWorldSpace = true;
            ring.startWidth = ring.endWidth = 0.11f;
            ring.startColor = ring.endColor = warn;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                ringMaterial = new Material(shader);
                if (ringMaterial.HasProperty("_BaseColor")) ringMaterial.SetColor("_BaseColor", Color.white);
                ring.material = ringMaterial;
            }
            ring.enabled = false;
        }
        // BEGINNER NOTE: MaterialPropertyBlock changes the appearance of one renderer without creating a new material for
        // BEGINNER NOTE: each color change.
        private void Paint(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            renderer.GetPropertyBlock(colors);
            colors.SetColor("_Color", color);
            colors.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(colors);
        }
        // BEGINNER NOTE: Play a short sound effect without replacing the AudioSource's main clip.
        private void Play(AudioClip clip) { if (clip != null) audioSource.PlayOneShot(clip, 0.65f); }
        // BEGINNER NOTE: Generate a simple rising or falling pitch by filling an array with audio samples.
        private static AudioClip MakeTone(string name, float start, float end, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[count];
            float phase = 0f;
            // BEGINNER NOTE: Run the spawn instructions once per new enemy.
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                // BEGINNER NOTE: Advance the wave phase according to the changing frequency. This produces the changing pitch.
                phase += 2f * Mathf.PI * Mathf.Lerp(start, end, t) / sampleRate;
                // BEGINNER NOTE: The second sine term fades the sound in and out to reduce abrupt clicks.
                samples[i] = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * t) * 0.35f;
            }
            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
        // BEGINNER NOTE: Unity calls Update once per frame. Here it checks for the test-arena reset key.
        private void Update()
        {
            if (!showDebugHUD || !PrototypeInput.RetryDown) return;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
#endif
        }
        // BEGINNER NOTE: Draw a basic diagnostic display showing health, current attack, completed cycles and active
        // BEGINNER NOTE: summons.
        private void OnGUI()
        {
            if (!showDebugHUD || health == null) return;
            GUILayout.BeginArea(new Rect(12, 12, 345, 170), GUI.skin.box);
            GUILayout.Label("TURNIP BOSS | " + CurrentState);
            GUILayout.Label("Boss HP: " + health.Current + "/" + health.maxHealth);
            GUILayout.Label("Player HP: " + (player != null ? player.Current.ToString() : "Unassigned"));
            GUILayout.Label("Cycles: " + CompletedCycles + " | Active adds: " + LivingSummons);
            GUILayout.Label("WASD / Mouse / Space / Shift / Left click");
            GUILayout.Label("Esc: release mouse | R: reset arena");
            GUILayout.EndArea();
        }
    }
}
