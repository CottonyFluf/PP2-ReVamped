// BEGINNER NOTE: Editor-only tool that creates a ready-to-test scene and wires up all required references.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FallenKingdom.Editor
{
    public static class CreateTurnipBossArena
    {
        // BEGINNER NOTE: Use a built-in Unity layer for actors, avoiding changes to the project's layer settings.
        private const int ActorLayer = 2;
        // BEGINNER NOTE: MenuItem adds a command to the Unity Editor menu. This file belongs in an Editor folder and is not
        // BEGINNER NOTE: runtime gameplay code.
        [MenuItem("Fallen Kingdom/Create Turnip Boss Arena")]
        // BEGINNER NOTE: Build and save a complete prototype scene automatically so beginners can test without manual
        // BEGINNER NOTE: setup.
        public static void Create()
        {
            // BEGINNER NOTE: Do not create a new scene during Play Mode. Ask the user to save existing edits before replacing
            // BEGINNER NOTE: the open scene.
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            // BEGINNER NOTE: Create the Scenes folder only if it does not already exist.
            if (!AssetDatabase.IsValidFolder("Assets/FallenKingdom/Scenes"))
                AssetDatabase.CreateFolder("Assets/FallenKingdom", "Scenes");
            // BEGINNER NOTE: Open an empty scene, then build a flat floor and four walls with cube primitives.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Box("Arena floor", new Vector3(0, -0.5f, 0), new Vector3(16, 1, 16));
            Box("North wall", new Vector3(0, 0.75f, 8), new Vector3(16.4f, 1.5f, 0.4f));
            Box("South wall", new Vector3(0, 0.75f, -8), new Vector3(16.4f, 1.5f, 0.4f));
            Box("East wall", new Vector3(8, 0.75f, 0), new Vector3(0.4f, 1.5f, 16.4f));
            Box("West wall", new Vector3(-8, 0.75f, 0), new Vector3(0.4f, 1.5f, 16.4f));
            // BEGINNER NOTE: The arena center is the reference for random points, boundaries and ground height.
            var center = new GameObject("Arena center (ground level)");
            center.transform.position = new Vector3(0, 0.05f, 0);
            // BEGINNER NOTE: Create the player root and attach the controller, health, attack and movement components.
            var player = new GameObject("Player");
            player.layer = ActorLayer;
            player.transform.position = new Vector3(0, 0.05f, -4.5f);
            var pc = player.AddComponent<CharacterController>();
            pc.height = 2f; pc.radius = 0.45f; pc.center = Vector3.up;
            var hp = player.AddComponent<Health>();
            hp.maxHealth = 100; hp.faction = Faction.Player;
            // BEGINNER NOTE: Use layer masks to include actor targets and allow world objects to block attacks.
            var melee = player.AddComponent<MeleeAttack>();
            melee.targetMask = 1 << ActorLayer; melee.obstructionMask = 1 << 0;
            var movement = player.AddComponent<PlayerController>();
            // BEGINNER NOTE: Attach the adapter that lets the boss suspend and restore player controls during a grab.
            player.AddComponent<TurnipGrabTarget>();
            // BEGINNER NOTE: Add the player's placeholder model and visual feedback, separate from its collision controller.
            GameObject playerBody = Visual(player.transform, PrimitiveType.Capsule, "Player body", Vector3.up, Vector3.one);
            var feedback = player.AddComponent<PrototypeVisual>();
            feedback.body = playerBody.GetComponent<Renderer>(); feedback.normalColor = new Color(0.15f, 0.65f, 0.95f);
            Visual(player.transform, PrimitiveType.Cube, "Player facing", new Vector3(0, 1.3f, 0.48f), new Vector3(0.18f, 0.18f, 0.25f));
            // BEGINNER NOTE: Create the main camera and audio listener, then connect its orbit script to the player.
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<Camera>(); cameraObject.AddComponent<AudioListener>();
            var orbit = cameraObject.AddComponent<OrbitCamera>();
            orbit.target = player.transform; orbit.obstructionMask = 1 << 0;
            movement.orbitCamera = orbit;
            // BEGINNER NOTE: Create the boss root with a CharacterController and 300 HP.
            var boss = new GameObject("Turnip Boss");
            boss.layer = ActorLayer;
            boss.transform.position = new Vector3(0, 0.05f, 3f);
            var bc = boss.AddComponent<CharacterController>();
            bc.height = 2.2f; bc.radius = 0.85f; bc.center = Vector3.up * 1.1f; bc.stepOffset = 0.2f;
            var bossHealth = boss.AddComponent<Health>();
            bossHealth.maxHealth = 300; bossHealth.faction = Faction.Enemy;
            // BEGINNER NOTE: Create a separate visual root so the boss can hide its body while moving underground.
            var body = new GameObject("Turnip visual root");
            body.layer = ActorLayer;
            body.transform.SetParent(boss.transform, false);
            GameObject bulb = Visual(body.transform, PrimitiveType.Sphere, "Turnip bulb", Vector3.up * 1.05f, new Vector3(1.8f, 2f, 1.8f));
            // Primitive leaves are a temporary silhouette, not final boss artwork.
            Visual(body.transform, PrimitiveType.Sphere, "Leaf left", new Vector3(-0.32f, 2.2f, 0), new Vector3(0.34f, 0.8f, 0.34f)).transform.localRotation = Quaternion.Euler(0, 0, 30);
            Visual(body.transform, PrimitiveType.Sphere, "Leaf right", new Vector3(0.32f, 2.2f, 0), new Vector3(0.34f, 0.8f, 0.34f)).transform.localRotation = Quaternion.Euler(0, 0, -30);
            Visual(body.transform, PrimitiveType.Cube, "Facing marker", new Vector3(0, 1.25f, 0.89f), new Vector3(0.25f, 0.25f, 0.15f));
            // BEGINNER NOTE: Attach the boss behavior and assign its required scene references.
            var turnip = boss.AddComponent<TurnipBoss>();
            turnip.player = hp; turnip.arenaCenter = center.transform;
            turnip.body = body; turnip.bodyRenderer = bulb.GetComponent<Renderer>();
            // BEGINNER NOTE: Add a directional light and ambient lighting so the temporary models are visible.
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f);
            // BEGINNER NOTE: Generate a unique scene path to avoid overwriting a previously saved test arena.
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/FallenKingdom/Scenes/TurnipBossArena.unity");
            if (EditorSceneManager.SaveScene(scene, path))
            {
                Selection.activeGameObject = boss;
                Debug.Log("Turnip boss arena saved at " + path + ". Press Play.");
            }
        }
        // BEGINNER NOTE: Helper method for solid floor and wall cubes. Their colliders remain enabled.
        private static void Box(string name, Vector3 position, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.position = position; go.transform.localScale = scale;
        }
        // BEGINNER NOTE: Helper method for visual-only child objects. Remove their colliders so they do not interfere with
        // BEGINNER NOTE: actor movement.
        private static GameObject Visual(Transform parent, PrimitiveType primitive, string name, Vector3 position, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name; go.layer = ActorLayer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            return go;
        }
    }
}
