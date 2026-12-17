// Imports Action, which is used to notify other scripts when health changes.
using System;
// Imports Unity classes such as MonoBehaviour and Mathf.
using UnityEngine;

// A namespace groups related scripts and helps avoid naming conflicts.
namespace FallenKingdom
{
    // An enum is a list of named choices. This identifies which team an object belongs to.
    public enum Faction { Player, Enemy }

    // Prevents more than one Health component from being attached to the same GameObject.
    // This class inherits MonoBehaviour so Unity can run its lifecycle methods.
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour
    {
        // The starting and maximum health. Min limits the value entered in the Inspector.
        [Min(1)] public int maxHealth = 100;
        // The team this object belongs to. It defaults to Player.
        public Faction faction = Faction.Player;
        // Other scripts can read Current, but only this class can assign it (private set).
        public int Current { get; private set; }
        // The => syntax returns the result of an expression. This is true at zero health or below.
        public bool IsDead => Current <= 0;
        // Other scripts (such as a health bar) can subscribe to receive current and maximum health.
        public event Action<int, int> Changed;
        // Notifies subscribed scripts when damage causes the object to die.
        public event Action Died;
        // Unity calls Awake when the component is initialized. Start with at least 1 health.
        private void Awake() => Current = Mathf.Max(1, maxHealth);

        // Subtracts the requested amount of health. Returns true if damage was accepted.
        public bool TakeDamage(int amount)
        {
            // Reject damage if the object is already dead OR the amount is zero or negative.
            if (IsDead || amount <= 0) return false;
            // Mathf.Max chooses the larger value, preventing health from going below zero.
            Current = Mathf.Max(0, Current - amount);
            // The ?. operator invokes the event only if there are subscribers to notify.
            Changed?.Invoke(Current, maxHealth);
            // If this hit reduced health to zero, notify any death-event subscribers.
            if (IsDead) Died?.Invoke();
            // Tell the calling script that damage was applied.
            return true;
        }
        // Restores maximum health, even if the object was previously dead. It does not reset other scripts.
        public void RestoreFull()
        {
            // Set current health back to the configured maximum, with a minimum of 1.
            Current = Mathf.Max(1, maxHealth);
            // Notify listeners of the restored health value so displays can update.
            Changed?.Invoke(Current, maxHealth);
        }
    }
}
