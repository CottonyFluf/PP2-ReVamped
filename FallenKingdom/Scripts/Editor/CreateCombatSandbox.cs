// BEGINNER NOTE: Editor-only generator for the original movement and combat test scene.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FallenKingdom.Editor
{
    public static class CreateCombatSandbox
    {
        // Use existing built-in layers so the sandbox does not change project settings.
        private const int ActorLayer = 2; // Ignore Raycast; explicitly included in melee overlap tests.
        private const int WorldMask = 1 << 0;
        private const int ActorMask = 1 << ActorLayer;

        // BEGINNER NOTE: Expose the scene creation tool as a Unity Editor menu command.
        [MenuItem("Fallen Kingdom/Create Combat Sandbox")]
        // BEGINNER NOTE: Generate a basic level containing a player, two enemies, obstacles, camera, lighting and HUD.
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Fallen Kingdom", "Exit Play Mode before creating a scene.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder("Assets/FallenKingdom/Scenes"))
                AssetDatabase.CreateFolder("Assets/FallenKingdom", "Scenes");
            // BEGINNER NOTE: Create an empty scene and add solid practice platforms using cube primitives.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Box("Arena floor", new Vector3(0, -0.5f, 4), new Vector3(20, 1, 24));
            Box("Jump practice 1", new Vector3(-5, 0.35f, 1), new Vector3(2, 0.7f, 2));
            Box("Jump practice 2", new Vector3(-5, 0.65f, 3.6f), new Vector3(2, 1.3f, 2));
            Box("Jump practice 3", new Vector3(-5, 0.95f, 6.2f), new Vector3(2, 1.9f, 2));
            Box("Camera and combat obstruction", new Vector3(5, 1.25f, 1), new Vector3(1, 2.5f, 4));

            // BEGINNER NOTE: Use the shared Actor helper to create the player, then attach movement and camera controls.
            GameObject player = Actor("Player", new Vector3(0, 0.05f, -5), Faction.Player, 100,
                new Color(0.15f, 0.65f, 0.95f));
            PlayerController movement = player.AddComponent<PlayerController>();
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            OrbitCamera orbit = cameraObject.AddComponent<OrbitCamera>();
            orbit.target = player.transform;
            orbit.obstructionMask = WorldMask;
            movement.orbitCamera = orbit;

            Health playerHealth = player.GetComponent<Health>();
            // BEGINNER NOTE: Create two enemies using different combat and movement statistics.
            Health husk = Enemy("Fae Husk", new Vector3(-1.5f, 0.05f, 3), playerHealth,
                50, 10, 2.6f, 0.4f, 1.1f, 100f, new Color(0.5f, 0.8f, 0.3f));
            Health sentinel = Enemy("Ruin Sentinel", new Vector3(2.5f, 0.05f, 10), playerHealth,
                75, 20, 1.6f, 0.75f, 1.8f, 150f, new Color(0.75f, 0.3f, 0.2f));
            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightObject.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f);
            var hud = new GameObject("Prototype HUD").AddComponent<PrototypeHUD>();
            hud.player = playerHealth;
            hud.enemies = new[] { husk, sentinel };
            // BEGINNER NOTE: Choose a unique scene file path to avoid overwriting an earlier test scene.
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/FallenKingdom/Scenes/CombatSandbox.unity");
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                Debug.LogError("Fallen Kingdom: unable to save the sandbox scene.");
                return;
            }
            Selection.activeGameObject = player;
            Debug.Log("Fallen Kingdom sandbox saved at " + path + ". Press Play to test.");
        }

        // BEGINNER NOTE: Create a solid cube on the default world layer.
        private static void Box(string name, Vector3 position, Vector3 scale)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = 0;
            box.transform.position = position;
            box.transform.localScale = scale;
        }
        // BEGINNER NOTE: Build a reusable actor with collision, health, melee and placeholder visual components.
        private static GameObject Actor(string name, Vector3 position, Faction faction, int hp, Color color)
        {
            var root = new GameObject(name);
            root.layer = ActorLayer;
            root.transform.position = position;
            var cc = root.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.45f;
            cc.center = Vector3.up;
            cc.stepOffset = 0.25f;
            var health = root.AddComponent<Health>();
            health.maxHealth = hp;
            health.faction = faction;
            var melee = root.AddComponent<MeleeAttack>();
            melee.targetMask = ActorMask;
            melee.obstructionMask = WorldMask;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Placeholder Body";
            visual.layer = ActorLayer;
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.up;
            var feedback = root.AddComponent<PrototypeVisual>();
            feedback.body = visual.GetComponent<Renderer>();
            feedback.normalColor = color;
            // A small front marker makes attack direction visible on an otherwise symmetric capsule.
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Facing Marker";
            marker.layer = ActorLayer;
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.SetParent(root.transform, false);
            marker.transform.localPosition = new Vector3(0, 1.3f, 0.48f);
            marker.transform.localScale = new Vector3(0.18f, 0.18f, 0.25f);
            return root;
        }
        // BEGINNER NOTE: Build an actor, customize its combat settings and add the enemy AI.
        private static Health Enemy(string name, Vector3 position, Health target, int hp, int damage,
            float speed, float windup, float cooldown, float arc, Color color)
        {
            GameObject root = Actor(name, position, Faction.Enemy, hp, color);
            var melee = root.GetComponent<MeleeAttack>();
            melee.damage = damage;
            melee.windup = windup;
            melee.cooldown = cooldown;
            melee.arcDegrees = arc;
            melee.range = name == "Ruin Sentinel" ? 2.2f : 1.9f;
            var brain = root.AddComponent<EnemyController>();
            brain.target = target;
            brain.speed = speed;
            brain.attackDistance = name == "Ruin Sentinel" ? 1.9f : 1.6f;
            return root.GetComponent<Health>();
        }
    }
}
