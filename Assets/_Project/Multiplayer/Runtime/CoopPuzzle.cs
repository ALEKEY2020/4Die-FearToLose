using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FourDie.Multiplayer
{
    /// <summary>Server checks two distinct players on different plates; no client-reported trigger trust.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public class CoopPuzzle : NetworkBehaviour
    {
        [SerializeField] private Transform plateA;
        [SerializeField] private Transform plateB;
        [SerializeField] private CoopDoor door;
        [SerializeField] private float activationRadius = 1.3f;
        private bool complete;

        private void Update()
        {
            if (!IsServer || complete || plateA == null || plateB == null || door == null) return;
            HashSet<ulong> first = new HashSet<ulong>();
            HashSet<ulong> second = new HashSet<ulong>();
            foreach (var player in FindObjectsByType<CoopPlayer>(FindObjectsSortMode.None))
            {
                if (!player.IsSpawned) continue;
                Vector3 p = player.transform.position;
                if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(plateA.position.x, 0, plateA.position.z)) <= activationRadius)
                    first.Add(player.OwnerClientId);
                if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(plateB.position.x, 0, plateB.position.z)) <= activationRadius)
                    second.Add(player.OwnerClientId);
            }
            foreach (ulong a in first)
                foreach (ulong b in second)
                    if (a != b)
                    {
                        complete = true;
                        door.OpenOnServer();
                        return;
                    }
        }
    }
}
