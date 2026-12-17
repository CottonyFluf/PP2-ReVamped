// Imports Unity tools for GameObjects, vectors, physics, and materials.
using UnityEngine;

// Groups the projectile with the other Fallen Kingdom scripts.
namespace FallenKingdom
{
    // Controls a projectile from creation to impact or expiration.
    // MonoBehaviour allows Unity to call Update and OnDestroy. Sealed prevents inheritance from this class.
    public sealed class SniperProjectile : MonoBehaviour
    {
        // A Vector3 stores three numbers (x, y, z). Here it represents the direction of travel.
        private Vector3 direction;
        // Speed is in Unity units per second, radius is the collision size, and remaining is time left in seconds.
        private float speed, radius, remaining;
        // The amount of health to remove from a player on impact.
        private int damage;
        // The Health component of the shooter, used to avoid hitting its own colliders.
        private Health owner;
        // A LayerMask selects which Unity physics layers the projectile can hit.
        private LayerMask mask;
        // Stores the material created for this projectile so it can be cleaned up later.
        private Material visualMaterial;

        // Creates and configures a new projectile. Static means another script can call this method
        // without already having a SniperProjectile component. The parameters supply all its settings.
        public static void Spawn(Vector3 origin, Vector3 direction, float speed, float radius,
            float lifetime, int damage, Health owner, LayerMask mask)
        {
            // Create a visible sphere at runtime and give it a name in the Hierarchy.
            GameObject shot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shot.name = "Sniper Projectile";
            // Swept collision is handled by this script, not by Rigidbody or the primitive collider.
            // Get the sphere's built-in collider. Disable it immediately, then request its removal.
            // The script will perform its own collision checks instead of relying on collision callbacks.
            Collider collider = shot.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            // Place the sphere at the firing position in world space.
            shot.transform.position = origin;
            // A sphere's diameter is twice its radius, so scale all three axes to match that size.
            shot.transform.localScale = Vector3.one * radius * 2f;
            // Attach this script to the sphere and keep a reference to the new component.
            SniperProjectile p = shot.AddComponent<SniperProjectile>();
            // Normalize the direction to a length of 1 (unless zero), so speed controls travel distance.
            p.direction = direction.normalized;
            // Use Mathf.Max to keep the speed, collision radius, and lifetime above their minimum values.
            p.speed = Mathf.Max(0.1f, speed);
            p.radius = Mathf.Max(0.02f, radius);
            p.remaining = Mathf.Max(0.1f, lifetime);
            // Copy the damage, shooter reference, and physics layer filter into the new component.
            p.damage = damage;
            p.owner = owner;
            p.mask = mask;
            // The Renderer controls how the object looks. Look for an unlit shader (not affected by scene lighting).
            Renderer renderer = shot.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            // If the URP shader is unavailable, try the built-in unlit color shader.
            if (shader == null) shader = Shader.Find("Unlit/Color");
            // Only create a custom material if a usable shader was found.
            if (shader != null)
            {
                // Create a material for this projectile. Different shaders use different color property names,
                // so check which ones exist before setting the color to red.
                p.visualMaterial = new Material(shader);
                if (p.visualMaterial.HasProperty("_BaseColor")) p.visualMaterial.SetColor("_BaseColor", Color.red);
                if (p.visualMaterial.HasProperty("_Color")) p.visualMaterial.SetColor("_Color", Color.red);
                // Assign the new material to the sphere's Renderer.
                renderer.sharedMaterial = p.visualMaterial;
            }
        }

        // Unity calls Update once per frame. This method handles movement, collisions, and lifetime.
        private void Update()
        {
            // Time.deltaTime is the time since the previous frame. Limit this step to the time left alive.
            float dt = Mathf.Min(Time.deltaTime, remaining);
            // Count down the lifetime and remember the projectile's starting position for this frame.
            remaining -= dt;
            Vector3 origin = transform.position;
            // Sphere casts can miss initial overlaps, so check those first.
            // OverlapSphere checks whether the projectile is already touching a collider.
            // The layer mask filters the results, and Ignore excludes trigger colliders.
            foreach (Collider c in Physics.OverlapSphere(origin, radius, mask, QueryTriggerInteraction.Ignore))
            {
                // Continue skips the current collider if it belongs to the shooter.
                if (IsOwner(c)) continue;
                // Handle the collision and return immediately so no more movement happens this frame.
                Impact(c);
                return;
            }
            // Distance = speed multiplied by time. This keeps travel consistent across frame rates.
            float distance = speed * dt;
            // Sweep a sphere along the movement path to catch objects between the old and new positions.
            // This helps prevent fast projectiles from passing through thin obstacles.
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, direction, distance,
                mask, QueryTriggerInteraction.Ignore);
            // Start with no selected hit and an infinitely large distance for comparison.
            Collider nearest = null;
            float nearestDistance = float.PositiveInfinity;
            // Check every result because SphereCastAll does not guarantee nearest-first ordering.
            foreach (RaycastHit hit in hits)
            {
                // Skip the shooter and any hit that is no closer than the best hit found so far.
                if (IsOwner(hit.collider) || hit.distance >= nearestDistance) continue;
                // Remember the closest valid collider and its distance.
                nearest = hit.collider;
                nearestDistance = hit.distance;
            }
            // If an obstacle was found, move to the hit distance, handle impact, and end this frame.
            if (nearest != null)
            {
                transform.position = origin + direction * nearestDistance;
                Impact(nearest);
                return;
            }
            // Move the full planned distance when nothing blocks the projectile.
            transform.position = origin + direction * distance;
            // Remove the projectile GameObject when its lifetime ends.
            if (remaining <= 0f) Destroy(gameObject);
        }

        // Checks whether a collider belongs to the shooter or one of its child objects.
        private bool IsOwner(Collider c)
        {
            // The && operator requires both conditions to be true. Checking for null first avoids
            // accessing a missing owner reference.
            return owner != null && (c.transform == owner.transform || c.transform.IsChildOf(owner.transform));
        }

        // Handles what happens when the projectile touches an eligible collider.
        private void Impact(Collider c)
        {
            // Look for a Health component on the collider's object or its parents (for child hitboxes).
            Health health = c.GetComponentInParent<Health>();
            // Only player-faction objects with Health take damage. Walls and other objects can still stop the shot.
            if (health != null && health.faction == Faction.Player) health.TakeDamage(damage);
            // Remove the entire projectile after impact, whether or not damage was dealt.
            Destroy(gameObject);
        }

        // Unity calls OnDestroy when this component is destroyed.
        private void OnDestroy()
        {
            // Release the runtime-created material to avoid leaving unused resources in memory.
            if (visualMaterial != null) Destroy(visualMaterial);
        }
    }
}
