using System;
using System.Linq;
using System.Reflection;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer.Editor
{
    public static class CoopGuardianPhysicsChecks
    {
        [MenuItem("4Die/Multiplayer/Validar Guardián conectado (Play Mode)")]
        public static void ValidateLive()
        {
            var state = UnityEngine.Object.FindObjectsByType<CoopGuardianState>();
            var guardians = UnityEngine.Object.FindObjectsByType<EnemigoGuardianIA>(FindObjectsInactive.Include);
            Require(Application.isPlaying && state.Length == 1 && state[0].IsSpawned && guardians.Length == 1,
                "un Guardián original y un objeto de estado en la sesión");
            var guardian = guardians[0];
            Require(guardian.enabled == state[0].IsServer
                && guardian.GetComponent<CharacterController>().enabled == state[0].IsServer
                && !guardian.GetComponent<PercepcionEnemigo>().enabled
                && !guardian.GetComponent<AnimadorGuardian>().enabled,
                "la máquina de estados y la cápsula se activan solo en el Host");
            var replication = state[0].GetComponent<NetworkTransform>();
            Require(replication.AuthorityMode == NetworkTransform.AuthorityModes.Server,
                "transformación con autoridad del servidor");
            Debug.Log("[4Die Guardián] PASS: instancia única, autoridad y separación de percepción/animación.");
        }

        [MenuItem("4Die/Multiplayer/Probar visión y ruta del Guardián (Play Mode)")]
        public static void Run()
        {
            if (!Application.isPlaying || CoopSessionMenu.Instance != null)
                throw new InvalidOperationException("Inicia Play Mode desde el menú sin una sesión online.");
            var scene = SceneManager.CreateScene("[Prueba Guardián 4Die]");
            try { ValidateGeometry(scene); }
            finally { SceneManager.UnloadSceneAsync(scene); }
        }

        public static void ValidateGeometry(Scene scene)
        {
            // Las consultas del Guardián usan la escena física por defecto. Colocar el montaje lejos del menú.
            var origin = new Vector3(500, 0, 500);
            Box(scene, origin + Vector3.down * 0.5f, new Vector3(10, 1, 8));
            var guardian = ObjectAt(scene, origin + new Vector3(-3, 1, 0));
            guardian.transform.forward = Vector3.right;
            var sensor = guardian.AddComponent<PercepcionEnemigo>();
            sensor.enabled = false;
            var body = guardian.AddComponent<CharacterController>();
            body.radius = .4f;
            body.height = 2f;
            body.stepOffset = .3f;
            var target = ObjectAt(scene, origin + new Vector3(3, 0, 0));
            var capsule = target.AddComponent<CharacterController>();
            capsule.center = Vector3.up;
            Physics.SyncTransforms();
            Require(See(sensor, target.transform), "una cápsula delante es visible");
            guardian.transform.forward = Vector3.left;
            Require(!See(sensor, target.transform), "la cápsula detrás queda fuera del cono");
            guardian.transform.forward = Vector3.right;
            var wall = Box(scene, origin + new Vector3(0, 2, 0), new Vector3(.2f, 4, 3));
            wall.gameObject.tag = "CristalPeligro";
            Physics.SyncTransforms();
            Require(!See(sensor, target.transform), "una pared opaca el objetivo");

            var grid = ObjectAt(scene, origin).AddComponent<GridNavegacion>();
            grid.enabled = false;
            grid.centro = origin;
            grid.tamano = new Vector2(10, 8);
            typeof(GridNavegacion).GetMethod("AjustarAgenteCooperativo", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(grid, new object[] { body });
            grid.Construir();
            var path = grid.BuscarCamino(guardian.transform.position, target.transform.position);
            Require(path != null && path.Any(point => Mathf.Abs(point.z - origin.z) > 1.5f),
                "A* rodea la pared con la cápsula del Guardián");

            var step = origin + Vector3.forward * 20f;
            Box(scene, step + new Vector3(-2, -.5f, 0), new Vector3(4, 1, 6));
            Box(scene, step + new Vector3(2, .5f, 0), new Vector3(4, 1, 6));
            Physics.SyncTransforms();
            grid.centro = step;
            grid.tamano = new Vector2(8, 6);
            grid.Construir();
            Require(grid.BuscarCamino(step + Vector3.left * 2, step + new Vector3(2, 1, 0)) == null,
                "A* no trata un desnivel de 1 m como escalón de 0,30 m");
            Debug.Log("[4Die Guardián] PASS: cono, oclusión, ruta alrededor de pared y límite de desnivel.");
        }

        private static bool See(PercepcionEnemigo sensor, Transform target)
            => (bool)typeof(PercepcionEnemigo).GetMethod("PuedeVer", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(sensor, new object[] { target, Vector3.Distance(sensor.transform.position, target.position) });

        private static GameObject ObjectAt(Scene scene, Vector3 position)
        {
            var go = new GameObject("[Prueba IA]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = position;
            return go;
        }

        private static BoxCollider Box(Scene scene, Vector3 center, Vector3 size)
        {
            var box = ObjectAt(scene, center).AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        private static void Require(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException("[4Die Guardián] FAIL: " + description);
        }
    }
}
