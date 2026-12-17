// BEGINNER NOTE: Temporary colors for damage, attack warnings and defeat.
using UnityEngine;

namespace FallenKingdom
{
    // Placeholder feedback for the sandbox, compatible with common lit shaders.
    public sealed class PrototypeVisual : MonoBehaviour
    {
        public Color normalColor = Color.white;
        public Renderer body;
        private Health health;
        private MeleeAttack melee;
        private MaterialPropertyBlock block;
        private int previousHealth;
        private float flashUntil;
        // BEGINNER NOTE: Find the actor's health and melee scripts, and prepare the reusable renderer property block.
        private void Start()
        {
            health = GetComponent<Health>();
            melee = GetComponent<MeleeAttack>();
            block = new MaterialPropertyBlock();
            previousHealth = health.Current;
        }
        // BEGINNER NOTE: Choose a color each frame based on defeat, recent damage or attack windup.
        private void Update()
        {
            if (body == null || health == null) return;
            // BEGINNER NOTE: Detect a decrease in HP and briefly flash the model to communicate a hit.
            if (health.Current < previousHealth) flashUntil = Time.time + 0.12f;
            previousHealth = health.Current;
            Color color = health.IsDead ? new Color(0.2f, 0.2f, 0.2f) :
                Time.time < flashUntil ? Color.white :
                melee.CurrentPhase == MeleeAttack.Phase.Windup ? new Color(1f, 0.65f, 0.1f) : normalColor;
            // BEGINNER NOTE: Change this renderer's colors without modifying the shared material.
            body.GetPropertyBlock(block);
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            body.SetPropertyBlock(block);
        }
    }
}
