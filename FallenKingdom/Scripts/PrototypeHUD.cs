// BEGINNER NOTE: Temporary test display and reset logic for the original combat sandbox.
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FallenKingdom
{
    // Temporary scene-only diagnostic display; not the final game UI.
    public sealed class PrototypeHUD : MonoBehaviour
    {
        public Health player;
        public Health[] enemies;
        public float lethalFallY = -10f;
        // BEGINNER NOTE: Check whether the player has fallen below the level, and handle the test reset key.
        private void Update()
        {
            if (player != null && !player.IsDead && player.transform.position.y < lethalFallY)
                player.TakeDamage(player.Current);
            if (PrototypeInput.RetryDown)
            {
#if UNITY_EDITOR
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    SceneManager.GetActiveScene().path, new LoadSceneParameters(LoadSceneMode.Single));
#else
                SceneManager.LoadScene(SceneManager.GetActiveScene().path);
#endif
            }
        }
        // BEGINNER NOTE: Draw temporary health, enemy state, instructions and defeat or completion messages on screen.
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 330, 250), GUI.skin.box);
            GUILayout.Label("THE FALLEN KINGDOM | Combat sandbox");
            if (player != null) GUILayout.Label($"Player HP: {player.Current}/{player.maxHealth}");
            bool allDefeated = enemies != null && enemies.Length > 0;
            if (enemies != null)
                foreach (Health enemy in enemies)
                {
                    if (enemy == null) { allDefeated = false; continue; }
                    EnemyController brain = enemy.GetComponent<EnemyController>();
                    string state = enemy.IsDead ? "Dead" : brain != null ? brain.CurrentState.ToString() : "Alive";
                    GUILayout.Label($"{enemy.name}: {enemy.Current}/{enemy.maxHealth} | {state}");
                    allDefeated &= enemy.IsDead;
                }
            if (player != null && player.IsDead) GUILayout.Label("Defeated. Press R to reset.");
            else if (allDefeated) GUILayout.Label("Sandbox cleared. Press R to reset.");
            GUILayout.Label("WASD / Mouse / Space / Shift / Left click");
            GUILayout.Label("Esc: release mouse | Click: recapture | R: reset");
            GUILayout.EndArea();
        }
    }
}
