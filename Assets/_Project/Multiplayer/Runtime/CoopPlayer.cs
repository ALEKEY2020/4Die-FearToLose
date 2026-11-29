using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourDie.Multiplayer
{
    [RequireComponent(typeof(NetworkObject))]
    public class CoopPlayer : NetworkBehaviour
    {
        [SerializeField] private float speed = 4f;
        private Vector2 input;
        private float nextInputSend;
        private Camera localCamera;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                int index = 0;
                foreach (ulong id in NetworkManager.Singleton.ConnectedClientsIds)
                {
                    if (id == OwnerClientId) break;
                    index++;
                }
                index %= 4;
                transform.position = new Vector3((index % 2) * 3f - 1.5f, 1f, (index / 2) * 3f - 4f);
            }
            if (IsOwner) localCamera = Camera.main;
        }

        private void Update()
        {
            if (IsOwner && IsSpawned && Time.unscaledTime >= nextInputSend)
            {
                nextInputSend = Time.unscaledTime + 0.05f;
                Vector2 axes = Vector2.zero;
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) axes.x -= 1;
                    if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) axes.x += 1;
                    if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) axes.y += 1;
                    if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) axes.y -= 1;
                }
                SendInputRpc(Vector2.ClampMagnitude(axes, 1f));
            }
            if (IsServer && IsSpawned)
            {
                Vector3 move = new Vector3(input.x, 0f, input.y);
                Vector3 target = transform.position + move * (speed * Time.deltaTime);
                target.x = Mathf.Clamp(target.x, -11f, 11f);
                target.z = Mathf.Clamp(target.z, -11f, 11f);
                transform.position = target;
            }
        }

        [Rpc(SendTo.Server)]
        private void SendInputRpc(Vector2 axes)
        {
            input = Vector2.ClampMagnitude(axes, 1f);
        }

        private void LateUpdate()
        {
            if (!IsOwner || localCamera == null) return;
            localCamera.transform.position = Vector3.Lerp(localCamera.transform.position,
                transform.position + new Vector3(0f, 8f, -10f), Time.deltaTime * 10f);
            localCamera.transform.LookAt(transform.position + Vector3.up);
        }

        public override void OnNetworkDespawn() { input = Vector2.zero; }
    }
}
