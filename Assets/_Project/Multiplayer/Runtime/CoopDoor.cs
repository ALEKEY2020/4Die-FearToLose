using Unity.Netcode;
using UnityEngine;

namespace FourDie.Multiplayer
{
    [RequireComponent(typeof(NetworkObject))]
    public class CoopDoor : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> open = new NetworkVariable<bool>();
        [SerializeField] private Renderer visual;
        [SerializeField] private Collider blocker;

        public override void OnNetworkSpawn()
        {
            open.OnValueChanged += OnChanged;
            Apply(open.Value);
        }
        public override void OnNetworkDespawn() { open.OnValueChanged -= OnChanged; }
        private void OnChanged(bool oldValue, bool newValue) { Apply(newValue); }
        private void Apply(bool value)
        {
            if (visual != null) visual.enabled = !value;
            if (blocker != null) blocker.enabled = !value;
        }
        public void OpenOnServer()
        {
            if (IsServer) open.Value = true;
        }
    }
}
