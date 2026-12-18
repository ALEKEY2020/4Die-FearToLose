using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer.Editor
{
    public static class CoopEnvironmentChecks
    {
        [MenuItem("4Die/Multiplayer/Probar contactos de daño y vendajes (Play Mode)")]
        public static void Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Inicia Play Mode desde el menú.");
            var scene = SceneManager.CreateScene("[Prueba entorno 4Die]", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try { ValidateContacts(scene); }
            finally { SceneManager.UnloadSceneAsync(scene); }
        }

        public static void ValidateContacts(Scene scene)
        {
            var zone = CreateTrigger<BoxCollider>(scene, "Zona", new Vector3(0f, 0.4f, 0f));
            zone.size = new Vector3(2f, 0.8f, 2f);
            var bandage = CreateTrigger<SphereCollider>(scene, "Vendaje", new Vector3(0.5f, 0.8f, 0f));
            bandage.radius = 0.2f;
            Physics.SyncTransforms();

            var buffer = new Collider[1]; // La consulta debe conservar los dos contactos al crecer.
            const float radius = 0.45f;
            Vector3 feet = new Vector3(0.3f, 0.04f, 0f);
            Vector3 top = Vector3.up * (2f - radius);
            int count = CoopLevelEnvironment.FindContacts(scene.GetPhysicsScene(),
                feet + Vector3.up * radius, feet + top, radius, 1, ref buffer);
            Require(buffer.Take(count).Contains(zone) && buffer.Take(count).Contains(bandage),
                "la cápsula dentro detecta tanto la zona como el vendaje");
            var exposure = new CoopZoneExposure();
            float hp = 100f;
            // Repetir el mismo resultado nativo en el paso actual debe seguir contando como una aplicación.
            for (int sample = 0; sample < 2; sample++)
                if (buffer.Take(count).Contains(zone) && exposure.TrySample(1, .02f))
                    hp = CoopHealthRules.Damage(hp, CoopHealthRules.ZoneDamage(hp, false, 20f, .02f));
            Require(Mathf.Abs(hp - 99.6f) < .001f, "el mismo trigger aplica 0,4 PV una sola vez");

            Vector3 outside = feet + Vector3.right * 3f;
            count = CoopLevelEnvironment.FindContacts(scene.GetPhysicsScene(),
                outside + Vector3.up * radius, outside + top, radius, 1, ref buffer);
            Require(count == 0, "una segunda cápsula fuera no recibe los efectos");

            bandage.gameObject.SetActive(false);
            Physics.SyncTransforms();
            count = CoopLevelEnvironment.FindContacts(scene.GetPhysicsScene(),
                feet + Vector3.up * radius, feet + top, radius, 1, ref buffer);
            Require(count == 1 && buffer[0] == zone, "el vendaje oculto deja de participar en la física");
            Debug.Log("[4Die Entorno] PASS: contactos por cápsula, expansión del búfer y retiro del vendaje.");
        }

        private static T CreateTrigger<T>(Scene scene, string name, Vector3 position) where T : Collider
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = position;
            var collider = go.AddComponent<T>();
            collider.isTrigger = true;
            return collider;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[4Die Entorno] FAIL: " + message);
        }
    }
}
