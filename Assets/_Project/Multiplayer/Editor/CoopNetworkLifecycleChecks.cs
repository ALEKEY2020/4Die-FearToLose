using System;
using System.Reflection;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;

namespace FourDie.Multiplayer.Editor
{
    /// <summary>Regresión nativa del bootstrap: ejecutar en Play Mode desde un menú sin sesión.</summary>
    public static class CoopNetworkLifecycleChecks
    {
        private static bool running;

        [MenuItem("4Die/Multiplayer/Validar ciclo de NetworkManager (Play Mode)")]
        public static async void Run()
        {
            if (!Application.isPlaying || running || CoopSessionMenu.Instance != null
                || UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include).Length != 0)
            {
                Debug.LogWarning("[4Die] Inicia Play en MenuScene, antes de entrar al lobby online, para ejecutar esta prueba aislada.");
                return;
            }

            running = true;
            CoopSessionMenu service = null;
            NetworkManager manager = null;
            var online = typeof(CoopSessionMenu).GetField("onlineLobby", BindingFlags.Static | BindingFlags.NonPublic);
            try
            {
                // No llama UGS, Authentication ni Relay, ni cambia de escena o guarda assets.
                service = new GameObject("[CoopNetworkLifecycleChecks]").AddComponent<CoopSessionMenu>();
                online.SetValue(null, true);
                Invoke(service, "PrepareNetworkManager");
                manager = NetworkManager.Singleton;
                Require(manager != null, "Se crea el singleton");
                Require(manager.NetworkConfig != null, "Se crea NetworkConfig antes de utilizarla");
                Require(manager.NetworkConfig.Prefabs != null, "Se crea el registro de prefabs");
                Require(manager.NetworkConfig.NetworkTransport == manager.GetComponent<UnityTransport>(), "El transporte pertenece al gestor");
                Require(manager.NetworkConfig.PlayerPrefab == null, "El lobby no genera avatares del prototipo");
                var avatarPrefab = Resources.Load<GameObject>(CoopLevelAvatar.ResourcePath);
                Require(avatarPrefab != null && manager.NetworkConfig.Prefabs.Contains(avatarPrefab),
                    "El prefab de etapa 2.1 está registrado antes del arranque");
                var pickupPrefab = Resources.Load<GameObject>("CoopLevelPickupState");
                Require(pickupPrefab != null && manager.NetworkConfig.Prefabs.Contains(pickupPrefab),
                    "El estado de vendajes está registrado antes del arranque");
                var guardianPrefab = Resources.Load<GameObject>("CoopGuardianState");
                Require(guardianPrefab != null && manager.NetworkConfig.Prefabs.Contains(guardianPrefab),
                    "El estado del Guardián está registrado antes del arranque");
                var config = manager.NetworkConfig;
                var prefabs = config.Prefabs;
                var transport = manager.GetComponent<UnityTransport>();

                Invoke(service, "PrepareNetworkManager");
                Require(NetworkManager.Singleton == manager && manager.NetworkConfig == config && config.Prefabs == prefabs,
                    "Preparar otra vez conserva gestor, configuración y registro");
                Require(manager.GetComponents<UnityTransport>().Length == 1, "No duplica el transporte");

                // Ejercita el arranque/cierre real de NGO sin reservar salas remotas.
                // Puerto efímero: no necesita utilizar el 7777 de otra aplicación.
                for (int cycle = 0; cycle < 3; cycle++)
                {
                    transport.SetConnectionData("127.0.0.1", 0, "127.0.0.1");
                    Require(manager.StartHost(), $"Arranca el host local en el ciclo {cycle + 1}");
                    Require(service.Participants.Length == 1, "Una sola suscripción registra un solo host");
                    await (Task)Invoke(service, "CleanupAsync");
                    Require(!manager.IsListening && !manager.ShutdownInProgress, "El cierre termina antes de reutilizar el gestor");
                    Require(!service.HasSession && service.Participants.Length == 0 && !service.Starting, "Limpia el estado anterior");
                    Require(manager.ConnectionApprovalCallback == null, "Retira la aprobación anterior");
                    Invoke(service, "PrepareNetworkManager");
                    Require(NetworkManager.Singleton == manager && manager.NetworkConfig == config
                            && manager.NetworkConfig.Prefabs == prefabs && manager.GetComponent<UnityTransport>() == transport,
                        "Reutiliza las mismas referencias después del cierre");
                    Require(manager.NetworkConfig.Prefabs.Contains(avatarPrefab), "Conserva el registro del avatar sin duplicarlo");
                    Require(manager.NetworkConfig.Prefabs.Contains(guardianPrefab), "Conserva el registro del Guardián");
                }

                await (Task)Invoke(service, "CleanupAsync");
                manager.NetworkConfig = null; // Simula el gestor parcial dejado por la excepción original.
                Invoke(service, "PrepareNetworkManager");
                Require(manager.NetworkConfig != null && manager.NetworkConfig.NetworkTransport == transport,
                    "Repara el gestor con configuración nula sin duplicarlo");
                Require(manager.GetComponents<UnityTransport>().Length == 1, "La reparación reutiliza UnityTransport");

                var repaired = manager.NetworkConfig;
                repaired.Prefabs = null;
                Invoke(service, "PrepareNetworkManager");
                Require(manager.NetworkConfig == repaired && repaired.Prefabs != null,
                    "Repara un registro ausente conservando la configuración");
                Require(UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include).Length == 1,
                    "Existe un único NetworkManager persistente");
                Debug.Log("[4Die] PASS: bootstrap, reparación y 3 ciclos nativos de arranque/cierre de NGO. Relay/Sessions requieren la prueba de invitación entre procesos.");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex is TargetInvocationException invocation ? invocation.InnerException : ex);
            }
            finally
            {
                try
                {
                    if (service != null) await (Task)Invoke(service, "CleanupAsync");
                }
                finally
                {
                    online.SetValue(null, false);
                    if (manager == null) manager = NetworkManager.Singleton;
                    if (manager != null) UnityEngine.Object.Destroy(manager.gameObject);
                    if (service != null) UnityEngine.Object.Destroy(service.gameObject);
                    running = false;
                }
            }
        }

        [MenuItem("4Die/Multiplayer/Validar aparición en Nivel3 (Play Mode)")]
        public static void ValidateLevelSpawns()
        {
            var coordinator = UnityEngine.Object.FindAnyObjectByType<CoopLevelSpawnCoordinator>();
            if (!Application.isPlaying || coordinator == null || CoopSessionMenu.Instance == null
                || !CoopSessionMenu.Instance.Playing)
            {
                Debug.LogWarning("[4Die Spawn] Ejecuta esta comprobación tras cargar Nivel3_3D desde el lobby online.");
                return;
            }
            if (CoopSessionMenu.Instance.Starting)
            {
                Debug.LogError("[4Die Spawn] Starting debe ser falso cuando el nivel ya está cargado.");
                return;
            }
            if (coordinator.Validate(out string error)) Debug.Log("[4Die Spawn] PASS\n" + coordinator.Diagnostics());
            else Debug.LogError("[4Die Spawn] FAIL: " + error + "\n" + coordinator.Diagnostics());
        }

        [MenuItem("4Die/Multiplayer/Validar movimiento y cámaras (Play Mode)")]
        public static void ValidateMovement()
        {
            var coordinator = UnityEngine.Object.FindAnyObjectByType<CoopLevelSpawnCoordinator>();
            if (!Application.isPlaying || coordinator == null)
            { Debug.LogWarning("[4Die Movimiento] Carga Nivel3_3D desde el lobby online."); return; }
            if (coordinator.ValidateMovement(out string error))
                Debug.Log("[4Die Movimiento] PASS: propietarios, autoridad, cápsulas, cámara, AudioListener y NetworkManager.");
            else Debug.LogError("[4Die Movimiento] FAIL: " + error);
        }

        private static object Invoke(CoopSessionMenu service, string method)
            => typeof(CoopSessionMenu).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(service, null);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[4Die] FAIL: " + message);
        }
    }
}
