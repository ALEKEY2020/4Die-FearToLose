using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourDie.Multiplayer
{
    [RequireComponent(typeof(NetworkObject))]
    public class CoopPlayer : NetworkBehaviour
    {
        [SerializeField] private float speed = 4f;
        [Tooltip("Animator del modelo humanoide (si queda vacío se busca en los hijos).")]
        [SerializeField] private Animator animator;

        private static readonly int AnimDie = Animator.StringToHash("Die");
        private const string EstadoMuerte = "Die";

        // Autoridad del servidor: solo el host decide quién muere; todos los clientes lo leen.
        private readonly NetworkVariable<bool> estaMuerto = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public bool EstaMuerto => estaMuerto.Value;

        private Vector2 input;
        private float nextInputSend;
        private Camera localCamera;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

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

            estaMuerto.OnValueChanged += AlCambiarMuerte;

            // Cliente que entra tarde: mostrar el cuerpo ya en el suelo sin repetir la caída.
            if (estaMuerto.Value && animator != null && animator.runtimeAnimatorController != null)
                animator.Play(EstadoMuerte, 0, 1f);
        }

        private void Update()
        {
            if (IsOwner && IsSpawned && !estaMuerto.Value && Time.unscaledTime >= nextInputSend)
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    // Tecla de prueba del prototipo: K = morir.
                    if (keyboard.kKey.wasPressedThisFrame) SolicitarMuerteRpc();
#endif
                }
                SendInputRpc(Vector2.ClampMagnitude(axes, 1f));
            }
            if (IsServer && IsSpawned && !estaMuerto.Value)
            {
                Vector3 move = new Vector3(input.x, 0f, input.y);
                Vector3 target = transform.position + move * (speed * Time.deltaTime);
                target.x = Mathf.Clamp(target.x, -11f, 11f);
                target.z = Mathf.Clamp(target.z, -11f, 11f);
                transform.position = target;
            }
        }

        /// <summary>Solo servidor: marca al jugador como muerto y lo replica a todos.</summary>
        public void Morir()
        {
            if (!IsServer || estaMuerto.Value) return;
            input = Vector2.zero;
            estaMuerto.Value = true;
        }

        [Rpc(SendTo.Server)]
        private void SendInputRpc(Vector2 axes)
        {
            if (estaMuerto.Value) return;
            input = Vector2.ClampMagnitude(axes, 1f);
        }

        [Rpc(SendTo.Server)]
        private void SolicitarMuerteRpc() => Morir();

        private void AlCambiarMuerte(bool anterior, bool actual)
        {
            if (!actual || anterior) return;
            if (animator != null && animator.runtimeAnimatorController != null)
                animator.SetTrigger(AnimDie);
        }

        private void LateUpdate()
        {
            if (!IsOwner || localCamera == null) return;
            localCamera.transform.position = Vector3.Lerp(localCamera.transform.position,
                transform.position + new Vector3(0f, 8f, -10f), Time.deltaTime * 10f);
            localCamera.transform.LookAt(transform.position + Vector3.up);
        }

        public override void OnNetworkDespawn()
        {
            input = Vector2.zero;
            estaMuerto.OnValueChanged -= AlCambiarMuerte;
        }
    }
}
