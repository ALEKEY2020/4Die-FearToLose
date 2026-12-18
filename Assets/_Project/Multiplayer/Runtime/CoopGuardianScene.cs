using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer
{
    /// <summary>Enlaza el Guardián original con un único objeto de estado creado para la partida.</summary>
    public sealed class CoopGuardianScene : MonoBehaviour
    {
        internal EnemigoGuardianIA Guardian { get; private set; }
        internal AnimadorGuardian Visual { get; private set; }
        internal GridNavegacion Grid { get; private set; }
        internal CoopSessionMenu Session { get; private set; }
        internal CoopGuardianState State { get; set; }
        internal string ConfigurationError { get; private set; }

        internal void Initialize(Scene level, CoopSessionMenu session)
        {
            Session = session;
            var roots = level.GetRootGameObjects();
            var guardians = roots.SelectMany(root => root.GetComponentsInChildren<EnemigoGuardianIA>()).ToArray();
            var grids = roots.SelectMany(root => root.GetComponentsInChildren<GridNavegacion>()).ToArray();
            if (guardians.Length != 1 || grids.Length != 1)
            {
                ConfigurationError = "Nivel3_3D requiere un Guardián y una rejilla de navegación.";
                return;
            }
            Guardian = guardians[0];
            Grid = grids[0];
            Visual = Guardian.GetComponent<AnimadorGuardian>();
            if (Visual == null || Visual.animator == null || Visual.animator.runtimeAnimatorController == null
                || !Guardian.TryGetComponent<CharacterController>(out _) || Guardian.Percepcion == null)
                ConfigurationError = "Faltan la cápsula, los sensores o el Animator del Guardián original.";
        }

        internal void Spawn(CoopLevelSpawnCoordinator roster, CoopLevelEnvironment environment)
        {
            if (State != null || Session.Network == null || !Session.Network.IsServer)
                throw new InvalidOperationException("Solo el Host crea el estado único del Guardián.");
            if (!string.IsNullOrEmpty(ConfigurationError)) throw new InvalidOperationException(ConfigurationError);
            var body = Guardian.GetComponent<CharacterController>();
            Grid.AjustarAgenteCooperativo(body);
            Physics.SyncTransforms();
            Grid.Construir();
            if (Grid.CeldasCaminables <= 0) throw new InvalidOperationException("La rejilla del Guardián no tiene celdas caminables.");

            var prefab = Resources.Load<GameObject>(CoopGuardianState.ResourcePath);
            var instance = Instantiate(prefab, Guardian.transform.position, Guardian.transform.rotation);
            SceneManager.MoveGameObjectToScene(instance, gameObject.scene);
            var state = instance.GetComponent<CoopGuardianState>();
            try
            {
                state.ConfigureHost(this, roster, environment);
                state.NetworkObject.Spawn(destroyWithScene: true);
                Guardian.ConfigurarCooperativo(Grid, state);
                body.enabled = true;
                Guardian.enabled = true;
            }
            catch
            {
                if (state.IsSpawned) state.NetworkObject.Despawn(true);
                else Destroy(instance);
                throw;
            }
        }

        internal void StopHost()
        {
            if (Guardian == null) return;
            Guardian.enabled = false;
            Guardian.GetComponent<CharacterController>().enabled = false;
            Guardian.Percepcion.IgnorarEnVision = null;
        }

        internal void Despawn()
        {
            if (State != null && State.IsSpawned && State.IsServer) State.NetworkObject.Despawn(true);
        }
    }
}
