//  NOTE: Shared hit point and death notification system used by the player, boss and summoned enemies.
using System;
using UnityEngine;

namespace FallenKingdom
{
    //  NOTE: An enum identifies which team an actor belongs to, allowing melee attacks to ignore friendly
    //  NOTE: targets.
    public enum Faction { Player, Enemy }

    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour
    {
        //  NOTE: Public values can be edited in the Unity Inspector. Min restricts the entered value there.
        [Min(1)] public int maxHealth = 100;
        public Faction faction = Faction.Player;
        //  NOTE: A private setter allows other scripts to read HP without directly changing it.
        public int Current { get; private set; }
        //  NOTE: This calculated property reports whether current HP has reached zero.
        public bool IsDead => Current <= 0;
        //  NOTE: Events notify other scripts when HP changes or the actor dies. The two int values are current and
        //  NOTE: maximum HP.
        public event Action<int, int> Changed;
        public event Action Died;
        //  NOTE: Initialize current HP when the component is created.
        private void Awake() => Current = Mathf.Max(1, maxHealth);

        //  NOTE: Subtract valid damage, never go below zero, and notify listeners. Return whether damage was
        //  NOTE: accepted.
        public bool TakeDamage(int amount)
        {
            if (IsDead || amount <= 0) return false;
            Current = Mathf.Max(0, Current - amount);
            //  NOTE: The ?. operator invokes the event only if it has subscribers.
            Changed?.Invoke(Current, maxHealth);
            if (IsDead) Died?.Invoke();
            return true;
        }
        //  NOTE: Reset current HP to maximum and notify health listeners.
        public void RestoreFull()
        {
            Current = Mathf.Max(1, maxHealth);
            //  NOTE: The ?. operator invokes the event only if it has subscribers.
            Changed?.Invoke(Current, maxHealth);
        }
    }
}
