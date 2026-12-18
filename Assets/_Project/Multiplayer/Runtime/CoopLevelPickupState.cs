using System;
using Unity.Netcode;
using UnityEngine;

namespace FourDie.Multiplayer
{
    /// <summary>Un objeto por nivel. El consumo sobrevive a la salida del avatar que recogió el vendaje.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class CoopLevelPickupState : NetworkBehaviour
    {
        internal const string ResourcePath = "CoopLevelPickupState";
        private readonly NetworkVariable<uint> consumed = new NetworkVariable<uint>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        internal uint Consumed => consumed.Value;

        internal static void RegisterPrefab(NetworkManager manager)
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null || !prefab.TryGetComponent<CoopLevelPickupState>(out _)
                || !prefab.TryGetComponent<NetworkObject>(out _))
                throw new InvalidOperationException("Falta el prefab del estado de vendajes.");
            if (!manager.NetworkConfig.Prefabs.Contains(prefab)) manager.AddNetworkPrefab(prefab);
        }

        public override void OnNetworkSpawn()
        {
            // La escena ya fue cargada. Solo hay un entorno cooperativo en el proceso.
            var environment = FindAnyObjectByType<CoopLevelEnvironment>();
            if (environment != null) environment.Bind(this);
        }

        internal bool TryConsume(int index)
        {
            if (!IsSpawned || !IsServer) return false;
            uint next = consumed.Value;
            if (!CoopHealthRules.TryConsume(ref next, index)) return false;
            consumed.Value = next;
            return true;
        }
    }
}
