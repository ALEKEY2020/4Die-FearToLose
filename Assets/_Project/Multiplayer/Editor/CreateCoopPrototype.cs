using FourDie.Multiplayer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using System.Linq;

namespace FourDie.Multiplayer.Editor
{
    public static class CreateCoopPrototype
    {
        private const string Root = "Assets/_Project/Multiplayer";

        [MenuItem("4Die/Multiplayer/Crear prototipo de prueba")]
        public static void Create()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("4Die", "Sal del Play Mode antes de generar la escena.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(Root + "/Generated");

            GameObject prefabSource = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            prefabSource.name = "CoopPlayer_Network";
            prefabSource.AddComponent<NetworkObject>();
            prefabSource.AddComponent<NetworkTransform>(); // Autoridad del servidor: mueve CoopPlayer en host.
            prefabSource.AddComponent<CoopPlayer>();
            prefabSource.transform.position = new Vector3(0f, 1f, 0f);
            AgregarModeloHumanoide(prefabSource);
            string prefabPath = Root + "/Generated/CoopPlayer_Network.prefab";
            GameObject playerPrefab = PrefabUtility.SaveAsPrefabAsset(prefabSource, prefabPath);
            Object.DestroyImmediate(prefabSource);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            scene.name = "CoopPrototype";
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(24f, 0.5f, 24f);

            GameObject networking = new GameObject("NetworkManager_Sessions");
            networking.AddComponent<UnityTransport>();
            var manager = networking.AddComponent<NetworkManager>();
            manager.NetworkConfig.NetworkTransport = networking.GetComponent<UnityTransport>();
            manager.NetworkConfig.PlayerPrefab = playerPrefab;
            manager.NetworkConfig.EnableSceneManagement = true;
            networking.AddComponent<CoopSessionMenu>();

            GameObject a = Marker("PressurePlate_A", new Vector3(-3f, 0.07f, 4f), new Color(0.1f, 0.75f, 0.8f));
            GameObject b = Marker("PressurePlate_B", new Vector3(3f, 0.07f, 4f), new Color(1f, 0.6f, 0.15f));
            var doorObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorObject.name = "CooperativeDoor";
            doorObject.transform.position = new Vector3(0f, 1.5f, 8f);
            doorObject.transform.localScale = new Vector3(4f, 3f, 0.5f);
            doorObject.AddComponent<NetworkObject>();
            var door = doorObject.AddComponent<CoopDoor>();
            SerializedObject sd = new SerializedObject(door);
            sd.FindProperty("visual").objectReferenceValue = doorObject.GetComponent<Renderer>();
            sd.FindProperty("blocker").objectReferenceValue = doorObject.GetComponent<Collider>();
            sd.ApplyModifiedPropertiesWithoutUndo();

            GameObject puzzleObject = new GameObject("CoopPuzzle_Server");
            puzzleObject.AddComponent<NetworkObject>();
            var puzzle = puzzleObject.AddComponent<CoopPuzzle>();
            SerializedObject sp = new SerializedObject(puzzle);
            sp.FindProperty("plateA").objectReferenceValue = a.transform;
            sp.FindProperty("plateB").objectReferenceValue = b.transform;
            sp.FindProperty("door").objectReferenceValue = door;
            sp.ApplyModifiedPropertiesWithoutUndo();

            string path = Root + "/Generated/CoopPrototype.unity";
            EditorSceneManager.SaveScene(scene, path);
            // Conservar el orden y el estado de todas las escenas existentes.
            if (!EditorBuildSettings.scenes.Any(entry => entry.path == path))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Concat(new[] { new EditorBuildSettingsScene(path, true) }).ToArray();
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("4Die", "Escena generada en " + path + ".\nEsta copia está aislada de MenuScene y MenuLobby.", "OK");
        }

        // Modelo humanoide con el Animator del jugador (incluye el estado Die) para ver la muerte en red.
        private const string ModeloCoop = "Assets/_Project/Personajes/personajeAndres.fbx";
        private const string ControllerCoop = "Assets/_Project/Animations/JugadorLaberinto.controller";

        internal static bool AgregarModeloHumanoide(GameObject capsula)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ModeloCoop);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerCoop);
            if (modelo == null || controller == null)
            {
                Debug.LogWarning("[4Die] Prototipo coop sin modelo humanoide: falta el modelo o JugadorLaberinto.controller.");
                return false;
            }

            // Copia sin vínculo de prefab: funciona tanto en escena como dentro de LoadPrefabContents.
            var instancia = Object.Instantiate(modelo, capsula.transform, false);
            instancia.name = "Modelo";
            instancia.transform.localPosition = new Vector3(0f, -1f, 0f); // Pies a la base de la cápsula.

            var animator = instancia.GetComponent<Animator>();
            if (animator == null) animator = instancia.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            var render = capsula.GetComponent<MeshRenderer>();
            if (render != null) render.enabled = false;
            return true;
        }

        private static GameObject Marker(string name, Vector3 position, Color color)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = name;
            obj.transform.position = position;
            obj.transform.localScale = new Vector3(1.2f, 0.07f, 1.2f);
            var renderer = obj.GetComponent<Renderer>();
            // Shared material is not mutated; per-renderer tint only for this prototype.
            Material material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            material.color = color;
            renderer.sharedMaterial = material;
            string materialPath = Root + "/Generated/" + name + ".mat";
            AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(materialPath));
            return obj;
        }

        private static void EnsureFolder(string path)
        {
            string[] segments = path.Split('/');
            string parent = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = parent + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, segments[i]);
                parent = next;
            }
        }
    }
}
