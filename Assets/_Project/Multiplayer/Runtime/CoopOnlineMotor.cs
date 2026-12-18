using StarterAssets;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourDie.Multiplayer
{
    /// <summary>Entrada del propietario; CharacterController y simulación exclusiva del servidor.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(CharacterController), typeof(NetworkTransform))]
    public sealed class CoopOnlineMotor : NetworkBehaviour
    {
        [Tooltip("Solo se leen parámetros del prefab de Starter Assets; no se instancia su controlador.")]
        [SerializeField] private ThirdPersonController movementReference = null;
        private CharacterController body;
        private CoopLevelAvatar avatar;
        private CoopAvatarHealth health;
        private NetworkTransform replication;
        private CoopInputGate inputGate;
        private CoopAvatarCollision collision;
        private CoopMotorTuning tuning;
        private Vector3 horizontalVelocity;
        private float turnVelocity;
        private double nextSend;
        private uint sequence, jumpSerial;
        private InputAction jumpInput;
        private int receivedJumpPresses, jumpLaunches;
        private int expiredInputSteps;
        private string lastJump = "";
        private CoopLocalCamera view;
        public bool Ready { get; private set; }
        public bool Grounded => collision != null && collision.Grounded;
        public uint LocalJumpPresses => jumpSerial;
        internal string InputDiagnostic
        {
            get
            {
                if (inputGate == null) return "";
                string age = inputGate.Accepted > 0
                    ? $"{(Time.realtimeSinceStartupAsDouble - inputGate.LastAcceptedAt) * 1000:F0} ms" : "—";
                return $"Entrada +{inputGate.Accepted}/-{inputGate.Rejected} · {age} · cad. {expiredInputSteps}";
            }
        }
        public string ServerJumpDiagnostic =>
            $"Host: {(Grounded ? "suelo" : "aire")} · {receivedJumpPresses} puls. · {jumpLaunches} impulsos"
            + (collision == null ? "" : $"\nContacto: {collision.Contacts}")
            + (lastJump.Length == 0 ? "" : "\n" + lastJump);
        public CoopLocalCamera LocalView => view;
        public CharacterController Body => body;
        public bool GuardsTransformRequests => replication != null && replication.OnClientRequestChange == RejectClientTransform;
        public bool HasDefinition => movementReference != null && GetComponent<CharacterController>() != null
            && GetComponent<CoopLevelAvatar>() != null
            && enabled && GetComponent<NetworkTransform>() != null && GetComponent<NetworkTransform>().enabled
            && GetComponent<NetworkTransform>().AuthorityMode == NetworkTransform.AuthorityModes.Server;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            avatar = GetComponent<CoopLevelAvatar>();
            health = GetComponent<CoopAvatarHealth>();
            replication = GetComponent<NetworkTransform>();
            body.enabled = false;
        }

        public override void OnNetworkSpawn()
        {
            if (!HasDefinition) { Debug.LogError("[4Die Movimiento] Falta referencia de movimiento o autoridad del servidor."); return; }
            tuning = ReadTuning(movementReference);
            inputGate = IsServer ? new CoopInputGate(OwnerClientId) : null;
            // NGO conserva un RPC SetState para propietarios aun en modo Server. No admitir posiciones del cliente.
            if (IsServer) replication.OnClientRequestChange = RejectClientTransform;
            body.enabled = IsServer; // Los proxies reciben el Transform; no ejecutan colisiones ni gravedad.
            if (IsServer) collision = new CoopAvatarCollision(body);
            if (IsClient && IsOwner)
            {
                view = CoopLocalCamera.Create(this);
                // Registrar el flanco en Input System aunque la pulsación termine antes de Update.
                jumpInput = new InputAction("Salto cooperativo", InputActionType.Button, "<Keyboard>/space");
                jumpInput.performed += RecordJump;
                jumpInput.Enable();
            }
            Ready = true;
        }

        private (Vector3 pos, Quaternion rotation, Vector3 scale) RejectClientTransform(Vector3 pos, Quaternion rotation, Vector3 scale)
            => (transform.position, transform.rotation, transform.localScale);

        internal static CoopMotorTuning ReadTuning(ThirdPersonController source)
        {
            float Limit(float value, float minimum, float maximum, float fallback) =>
                CoopInputGate.Finite(value) ? Mathf.Clamp(value, minimum, maximum) : fallback;
            return new CoopMotorTuning
            {
                Walk = Limit(source.MoveSpeed, 0.1f, 12, 2),
                Sprint = Limit(source.SprintSpeed, 0.1f, 12, 5.335f),
                Acceleration = Limit(source.SpeedChangeRate, 1, 50, 10),
                RotationSmooth = Limit(source.RotationSmoothTime, 0.01f, 0.3f, 0.12f),
                Height = Limit(source.JumpHeight, 0.1f, 3, 1.2f),
                Gravity = Limit(source.Gravity, -50, -1, -15),
                Coyote = Limit(source.CoyoteTime, 0.02f, 0.3f, 0.15f),
                Buffer = Limit(source.JumpBufferTime, 0.02f, 0.3f, 0.15f),
                JumpCooldown = Limit(source.JumpTimeout, 0, 1, 0.3f),
                JumpCut = Limit(source.JumpCutMultiplier, 0.1f, 1, 0.5f),
                FallMultiplier = Limit(source.FallGravityMultiplier, 1, 3, 1.5f)
            };
        }

        private bool CanPlay => CoopSessionMenu.Instance != null && CoopSessionMenu.Instance.Playing;
        private bool ControlsCaptured => health != null && health.Alive && view != null
            && view.ControlsCaptured && !UIFabrica.EscribiendoTexto;

        private void RecordJump(InputAction.CallbackContext context)
        {
            if (Ready && IsSpawned && IsOwner && CanPlay && ControlsCaptured) jumpSerial++;
        }

        private void Update()
        {
            if (!Ready || !IsSpawned || !IsOwner || !IsClient || view == null || !CanPlay) return;
            bool controls = ControlsCaptured;
            var keyboard = Keyboard.current;
            if (Time.unscaledTimeAsDouble < nextSend) return;
            nextSend = Time.unscaledTimeAsDouble + 1.0 / 30;
            float x = 0, z = 0;
            bool sprint = false;
            if (controls && keyboard != null)
            {
                x = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
                z = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
                sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            }
            Send(x, z, sprint, controls && jumpInput != null && jumpInput.IsPressed(), controls);
        }

        private void Send(float x, float z, bool sprint, bool held, bool active)
        {
            sequence++;
            float yaw = view != null ? view.Yaw : transform.eulerAngles.y;
            if (IsServer) Receive(NetworkManager.LocalClientId, x, z, yaw, sprint, held, sequence, jumpSerial, active);
            else SubmitInputRpc(x, z, yaw, sprint, held, sequence, jumpSerial, active);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
        private void SubmitInputRpc(float x, float z, float yaw, bool sprint, bool held, uint packet, uint jumpId, bool active,
            RpcParams rpcParams = default)
        {
            Receive(rpcParams.Receive.SenderClientId, x, z, yaw, sprint, held, packet, jumpId, active);
        }

        private void Receive(ulong sender, float x, float z, float yaw, bool sprint, bool held, uint packet, uint jumpId, bool active)
        {
            if (!Ready || !IsServer || !IsSpawned || sender != OwnerClientId || inputGate == null
                || CoopSessionMenu.Instance == null || !CoopSessionMenu.Instance.Playing) return;
            // NGO recibe en EarlyUpdate. unscaledTimeAsDouble cambia de reloj dentro de FixedUpdate.
            inputGate.Accept(sender, new CoopMovementInput(x, z, yaw, sprint, held, packet, jumpId, active),
                Time.realtimeSinceStartupAsDouble);
        }

        private void FixedUpdate()
        {
            if (!Ready || !IsSpawned || !IsServer || !body.enabled || NetworkManager.ShutdownInProgress
                || CoopSessionMenu.Instance == null || !CoopSessionMenu.Instance.Playing) return;
            float dt = Mathf.Min(Time.fixedDeltaTime, 0.05f);
            bool fresh = inputGate.Read(Time.realtimeSinceStartupAsDouble, out var input, out bool pressed);
            if (!fresh && inputGate.Accepted > 0 && health.Alive) expiredInputSteps++;
            if (!health.Alive)
            {
                input = default;
                pressed = false;
                collision.CancelPendingJump();
            }
            if (!fresh || !input.Active) horizontalVelocity = Vector3.zero;
            var direction = Quaternion.Euler(0, input.Yaw, 0) * new Vector3(input.X, 0, input.Z);
            var target = direction * ((input.Sprint ? tuning.Sprint : tuning.Walk) * health.CrystalSpeed);
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, tuning.Acceleration * dt);
            if (direction.sqrMagnitude > 0.0001f)
            {
                float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, Mathf.SmoothDampAngle(transform.eulerAngles.y, yaw,
                    ref turnVelocity, tuning.RotationSmooth, float.PositiveInfinity, dt), 0);
            }
            health.BeginMovement();
            var actual = collision.Move(horizontalVelocity, tuning, pressed, input.JumpHeld, dt);
            health.EndMovement(body, dt);
            horizontalVelocity = new Vector3(actual.x, 0, actual.z) / dt; // Tras el contacto, conservar solo velocidad real.
            avatar.RecordMovement(horizontalVelocity.magnitude, collision.Grounded, collision.StartedJump, dt);
            if (pressed)
            {
                receivedJumpPresses++;
                lastJump = collision.HadSupport ? "Pulsación con apoyo" : "Pulsación en el aire";
            }
            if (collision.StartedJump)
            {
                jumpLaunches++;
                lastJump = $"Salto: ΔY {actual.y:F2} m · {collision.Contacts}";
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && Ready && IsSpawned && IsOwner && IsClient && NetworkManager.IsListening
                && !NetworkManager.ShutdownInProgress) Send(0, 0, false, false, false);
        }

        public override void OnNetworkDespawn()
        {
            Ready = false;
            if (jumpInput != null)
            {
                jumpInput.performed -= RecordJump;
                jumpInput.Dispose();
                jumpInput = null;
            }
            if (body != null) body.enabled = false;
            if (view != null) view.Detach(this);
            inputGate = null;
            collision = null;
            if (replication != null && replication.OnClientRequestChange == RejectClientTransform)
                replication.OnClientRequestChange = null;
            horizontalVelocity = Vector3.zero;
        }
    }
}
