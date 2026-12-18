using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer
{
    /// <summary>
    /// Único flujo de conexión: Sessions configura Relay y arranca/detiene NGO.
    /// Conserva el menú de CoopPrototype y sirve al lobby original.
    /// El lobby usa mensajes NGO y no necesita un prefab de jugador.
    /// </summary>
    public class CoopSessionMenu : MonoBehaviour
    {
        private const string CommandMessage = "4Die.Lobby.Command.v1";
        private const string StateMessage = "4Die.Lobby.State.v1";
        private const ushort ProtocolVersion = 6; // Etapa 2.6: estado y transformación del Guardián.
        public static CoopSessionMenu Instance { get; private set; }
        // Permanece verdadero durante el cierre de objetos al salir de la aplicación:
        // OnDestroy no debe habilitar un autoguardado individual desde la vista online.
        public static bool OnlineLobbyEnabled => onlineLobby;

        public bool Busy { get; private set; }
        public bool HasSession => session != null;
        public bool IsHost => session != null && session.IsHost && manager != null && manager.IsHost;
        public bool Starting { get; private set; }
        public bool LevelReady { get; private set; }
        public bool Playing => HasSession && LevelReady;
        internal NetworkManager Network => manager;
        public int SelectedCharacter { get; private set; } = GameSessionManager.PersonajePorDefecto;
        public string Status { get; private set; } = "Crea una sala o introduce un código de invitación.";
        public string Code => session?.Code ?? "";
        public ulong LocalClientId => manager != null ? manager.LocalClientId : ulong.MaxValue;
        public CoopLobbyState.Participant[] Participants { get; private set; } = Array.Empty<CoopLobbyState.Participant>();
        public bool LocalReady => Participants.Any(p => p.ClientId == LocalClientId && p.Ready);
        public bool CanStart => !Busy && IsHost && serverLobby != null && serverLobby.CanStart
                                && manager.ConnectedClientsIds.Count == Participants.Length;
        public event Action Changed;

        private ISession session;
        private NetworkManager manager;
        private CustomMessagingManager messaging;
        private CoopLobbyState serverLobby;
        private static bool onlineLobby;
        private bool closing, quitting, returnToMenu, ownsNetwork;
        private string pendingDisconnect, originalHost;
        private string joinCode = "";
        private CancellationTokenSource connectionCancellation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            onlineLobby = false;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            DontDestroyOnLoad(transform.root.gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        public static void OpenOnlineLobby()
        {
            if (Instance == null) new GameObject("[CoopSession4Die]").AddComponent<CoopSessionMenu>();
            if (Instance.Busy || Instance.HasSession) return;
            onlineLobby = true;
            Instance.SelectedCharacter = GameSessionManager.LeerPersonajeGuardado();
            Instance.Status = "Crea una sala o introduce un código de invitación.";
            InterfazGlobal.CargarEscena("MenuLobby");
        }

        private async Task InitializeAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private void PrepareNetworkManager()
        {
            var managers = FindObjectsByType<NetworkManager>(FindObjectsInactive.Include);
            if (managers.Length > 1) throw new InvalidOperationException("Hay más de un NetworkManager en ejecución.");
            // Sessions usa NetworkManager.Singleton. Reutilizar también un gestor persistente,
            // sin crear otro si el singleton no aparece en la búsqueda de objetos de la escena.
            manager = managers.Length == 1 ? managers[0] : NetworkManager.Singleton;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton != manager)
                throw new InvalidOperationException("El singleton de Netcode pertenece a otro NetworkManager.");
            if (manager == null)
            {
                var root = new GameObject("[NetworkManager4Die]");
                // NGO 2.13.3 no inicializa NetworkConfig al añadir el componente en runtime.
                // Configurar antes de Awake/OnEnable, no depender del Inspector ni de Reset.
                root.SetActive(false);
                var transport = root.AddComponent<UnityTransport>();
                manager = root.AddComponent<NetworkManager>();
                manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
            }
            if (manager.IsListening || manager.ShutdownInProgress)
                throw new InvalidOperationException("Netcode todavía está conectado o cerrándose.");

            if (manager.transform.parent != null)
                throw new InvalidOperationException("NetworkManager debe estar en un objeto raíz para persistir entre escenas.");

            // Reparar también el gestor incompleto que pudo quedar de un intento fallido.
            // Mantener la configuración y las listas de prefabs existentes cuando son válidas.
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.Prefabs ??= new NetworkPrefabs();
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists ??= new List<NetworkPrefabsList>();
            if (manager.NetworkConfig.NetworkTransport == null)
                manager.NetworkConfig.NetworkTransport = manager.GetComponent<UnityTransport>()
                    ?? manager.gameObject.AddComponent<UnityTransport>();
            if (!(manager.NetworkConfig.NetworkTransport is UnityTransport unityTransport))
                throw new InvalidOperationException("La sesión necesita UnityTransport.");
            if (unityTransport.gameObject != manager.gameObject)
                throw new InvalidOperationException("UnityTransport debe estar en el mismo objeto persistente que NetworkManager.");

            unityTransport.enabled = true;
            manager.gameObject.SetActive(true);
            manager.enabled = true;
            DontDestroyOnLoad(manager.gameObject);
            if (NetworkManager.Singleton != manager)
                throw new InvalidOperationException("No se pudo activar el singleton de NetworkManager para Sessions.");

            DetachNetworkCallbacks();
            if (!onlineLobby) { ownsNetwork = true; return; } // El prototipo conserva su configuración.
            if (manager.ConnectionApprovalCallback != null)
                throw new InvalidOperationException("El NetworkManager ya tiene otro validador de conexiones.");
            ownsNetwork = true;
            manager.NetworkConfig.PlayerPrefab = null; // Aparición manual después de la carga completa.
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.ProtocolVersion = ProtocolVersion;
            CoopLevelAvatar.RegisterPrefab(manager);
            CoopLevelPickupState.RegisterPrefab(manager);
            CoopGuardianState.RegisterPrefab(manager);
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnServerStarted += AttachMessaging;
            manager.OnClientStarted += AttachMessaging;
            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            serverLobby = new CoopLobbyState();
            Starting = LevelReady = false;
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = !closing && !Starting && !Playing && serverLobby != null
                                && manager.ConnectedClientsIds.Count < CoopLobbyState.MaxPlayers;
            response.CreatePlayerObject = false;
            response.Pending = false;
            response.Reason = response.Approved ? "" : "La sala está llena o la partida está comenzando.";
        }

        // Sessions es quien llama a StartHost/StartClient y configura Relay.
        public async Task CreateAsync()
        {
            if (Busy || HasSession) return;
            Busy = true;
            Status = "Creando sala con Relay...";
            Notify();
            try
            {
                PrepareNetworkManager();
                connectionCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                await InitializeAsync();
                var options = new SessionOptions { MaxPlayers = CoopLobbyState.MaxPlayers, IsPrivate = true }
                    .WithRelayNetwork();
                BindSession(await MultiplayerService.Instance.CreateSessionAsync(options, connectionCancellation.Token));
                Status = "Sala creada. Comparte el código y marca Listo.";
            }
            catch (Exception ex)
            {
                await CleanupAsync();
                Status = "No se pudo crear la sala: " + ex.Message;
                Debug.LogException(ex);
            }
            finally
            {
                connectionCancellation?.Dispose();
                connectionCancellation = null;
                Busy = false;
                Notify();
            }
        }

        public async Task JoinAsync(string code)
        {
            if (Busy || HasSession) return;
            code = code?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code)) { Status = "Introduce el código de invitación."; Notify(); return; }
            Busy = true;
            Status = "Conectando con Relay...";
            Notify();
            try
            {
                PrepareNetworkManager();
                connectionCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                await InitializeAsync();
                BindSession(await MultiplayerService.Instance.JoinSessionByCodeAsync(code, null, connectionCancellation.Token));
                Status = "Conectado. Elige tu personaje y marca Listo.";
            }
            catch (Exception ex)
            {
                await CleanupAsync();
                Status = "No se pudo entrar: " + ex.Message;
                Debug.LogException(ex);
            }
            finally
            {
                connectionCancellation?.Dispose();
                connectionCancellation = null;
                Busy = false;
                Notify();
            }
        }

        private void BindSession(ISession value)
        {
            session = value;
            originalHost = session.Host;
            session.Deleted += OnSessionLost;
            session.RemovedFromSession += OnSessionLost;
            session.SessionHostChanged += OnSessionHostChanged;
            if (onlineLobby) { AttachMessaging(); SendCommand(1, SelectedCharacter); }
        }

        public void SelectCharacter(int index)
        {
            if (Busy || Starting || Playing || !CoopLobbyState.ValidCharacter(index)) return;
            SelectedCharacter = index;
            if (HasSession) SendCommand(1, index);
            Notify();
        }

        public void ToggleReady()
        {
            if (Busy || Starting || Playing || !HasSession) return;
            SendCommand(2, LocalReady ? 0 : 1);
        }

        private void AttachMessaging()
        {
            if (!onlineLobby || manager == null || manager.CustomMessagingManager == null || messaging != null) return;
            messaging = manager.CustomMessagingManager;
            messaging.RegisterNamedMessageHandler(CommandMessage, ReceiveCommand);
            messaging.RegisterNamedMessageHandler(StateMessage, ReceiveState);
            manager.SceneManager.OnSceneEvent += OnNetworkSceneEvent;
        }

        private void OnClientConnected(ulong clientId)
        {
            AttachMessaging();
            if (manager.IsServer)
            {
                if (!serverLobby.Join(clientId, clientId == manager.LocalClientId ? SelectedCharacter : 2))
                {
                    manager.DisconnectClient(clientId, "La partida está comenzando o la sala está llena.");
                    return;
                }
                BroadcastState();
            }
            if (clientId == manager.LocalClientId) SendCommand(1, SelectedCharacter);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (closing || quitting) return;
            if (manager.IsServer)
            {
                serverLobby?.Remove(clientId);
                if (Starting) pendingDisconnect = "Un participante salió durante la transición. Vuelve a crear la sala.";
                else BroadcastState();
            }
            else if (clientId == manager.LocalClientId)
                pendingDisconnect = "Se perdió la conexión con el anfitrión. Puedes crear o unirte a otra sala.";
        }

        private void SendCommand(byte command, int value)
        {
            if (manager == null || !manager.IsConnectedClient || messaging == null) return;
            if (manager.IsServer) ApplyCommand(manager.LocalClientId, command, value);
            else
            {
                using var writer = new FastBufferWriter(8, Allocator.Temp);
                writer.WriteValueSafe(command);
                writer.WriteValueSafe(value);
                messaging.SendNamedMessage(CommandMessage, NetworkManager.ServerClientId, writer);
            }
        }

        private void ReceiveCommand(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer || reader.Length - reader.Position != sizeof(byte) + sizeof(int)) return;
            reader.ReadValueSafe(out byte command);
            reader.ReadValueSafe(out int value);
            ApplyCommand(sender, command, value); // Identidad obtenida de NGO, nunca del payload.
        }

        private void ApplyCommand(ulong sender, byte command, int value)
        {
            if (closing || !manager.ConnectedClientsIds.Contains(sender) || Starting || Playing) return;
            bool valid = command == 1 ? serverLobby.Select(sender, value)
                : command == 2 && (value == 0 || value == 1) && serverLobby.SetReady(sender, value == 1);
            if (valid) BroadcastState();
        }

        private void BroadcastState()
        {
            if (manager == null || !manager.IsServer || messaging == null) return;
            Participants = serverLobby.Snapshot;
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteValueSafe(Starting);
            writer.WriteValueSafe(LevelReady);
            writer.WriteValueSafe(Participants.Length);
            foreach (var player in Participants)
            {
                writer.WriteValueSafe(player.ClientId);
                writer.WriteValueSafe(player.CharacterIndex);
                writer.WriteValueSafe(player.Ready);
            }
            foreach (ulong clientId in manager.ConnectedClientsIds)
                if (clientId != manager.LocalClientId) messaging.SendNamedMessage(StateMessage, clientId, writer);
            Notify();
        }

        private void ReceiveState(ulong sender, FastBufferReader reader)
        {
            int payloadLength = reader.Length - reader.Position;
            if (manager.IsServer || sender != NetworkManager.ServerClientId || payloadLength < 6) return;
            reader.ReadValueSafe(out bool starting);
            reader.ReadValueSafe(out bool loaded);
            reader.ReadValueSafe(out int count);
            if (count < 1 || count > CoopLobbyState.MaxPlayers || payloadLength != 6 + count * 13) return;
            var players = new CoopLobbyState.Participant[count];
            for (int i = 0; i < count; i++)
            {
                reader.ReadValueSafe(out ulong id);
                reader.ReadValueSafe(out int character);
                reader.ReadValueSafe(out bool ready);
                if (!CoopLobbyState.ValidCharacter(character)) return;
                players[i] = new CoopLobbyState.Participant(id, character, ready);
            }
            Participants = players;
            Starting = starting;
            LevelReady = loaded;
            // La confirmación de sincronización de escena y los mensajes del lobby pueden
            // llegar por canales distintos. Reenviar la selección si el primer snapshot
            // aún contiene el modelo por defecto asignado durante la conexión.
            if (!starting && !loaded && HasSession && players.Any(p => p.ClientId == LocalClientId && p.CharacterIndex != SelectedCharacter))
                SendCommand(1, SelectedCharacter);
            Notify();
        }

        public async Task StartGameAsync()
        {
            if (!CanStart || !Application.CanStreamedLevelBeLoaded("Nivel3_3D"))
            {
                Status = "Solo el host puede iniciar: hacen falta 2–4 jugadores listos y Nivel3_3D en la compilación.";
                Notify();
                return;
            }
            if (!serverLobby.BeginStart()) return;
            Busy = Starting = true;
            BroadcastState();
            var currentSession = session;
            try
            {
                currentSession.AsHost().IsLocked = true;
                await currentSession.AsHost().SavePropertiesAsync();
                // Revalidar después de la operación remota; el roster está congelado al comenzar.
                if (pendingDisconnect != null || !IsHost || Participants.Length < CoopLobbyState.MinPlayers
                    || manager.ConnectedClientsIds.Count != Participants.Length)
                    throw new InvalidOperationException("Cambió la conexión de los participantes antes de comenzar.");
                var result = manager.SceneManager.LoadScene("Nivel3_3D", LoadSceneMode.Single);
                if (result != SceneEventProgressStatus.Started)
                    throw new InvalidOperationException("Netcode no pudo iniciar la carga: " + result);
                Status = "Cargando Nivel3_3D en todos los participantes...";
            }
            catch (Exception ex)
            {
                Starting = false;
                serverLobby.CancelStart();
                try
                {
                    currentSession.AsHost().IsLocked = false;
                    await currentSession.AsHost().SavePropertiesAsync();
                }
                catch (Exception unlockError) { Debug.LogException(unlockError); pendingDisconnect = "No se pudo reabrir la sala."; }
                Status = "No se pudo iniciar: " + ex.Message;
                Debug.LogException(ex);
                BroadcastState();
            }
            finally { Busy = false; Notify(); }
        }

        private void OnNetworkSceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.SceneName != "Nivel3_3D" || sceneEvent.SceneEventType != SceneEventType.LoadEventCompleted) return;
            if (manager.IsServer)
            {
                if (sceneEvent.ClientsThatTimedOut.Count > 0)
                    pendingDisconnect = "Un participante no completó la carga del nivel. Vuelve a crear la sala.";
                else
                {
                    Starting = false;
                    LevelReady = true;
                    Status = "Nivel3_3D cargado. Etapa 2.2: movimiento y cámaras online.";
                    BroadcastState();
                }
            }
        }

        internal void AbortLevelSpawn(string reason)
        {
            if (!closing && manager != null && manager.IsServer)
                pendingDisconnect = "No se pudo preparar la aparición: " + reason;
        }

        public async Task LeaveAsync()
        {
            if (Busy) return;
            Busy = true;
            Notify();
            try
            {
                await CleanupAsync();
                Status = "Desconectado. Puedes crear o unirte a otra sala.";
            }
            finally { Busy = false; Notify(); }
        }

        public async Task ExitToMenuAsync()
        {
            if (Busy) return;
            returnToMenu = true;
            await LeaveAsync();
            // Sigue activo durante OnDestroy del nivel para proteger el guardado individual.
            InterfazGlobal.CargarEscena("MenuScene");
        }

        private async Task CleanupAsync()
        {
            closing = true;
            var oldSession = session;
            if (oldSession != null)
            {
                oldSession.Deleted -= OnSessionLost;
                oldSession.RemovedFromSession -= OnSessionLost;
                oldSession.SessionHostChanged -= OnSessionHostChanged;
                try
                {
                    if (oldSession.IsHost) await oldSession.AsHost().DeleteAsync();
                    else await oldSession.LeaveAsync();
                }
                catch (Exception ex) { Debug.LogWarning("[4Die] Cierre de sesión: " + ex.Message); }
            }
            // Respaldo de cierre; nunca un segundo arranque de conexión.
            if (ownsNetwork && manager != null && manager.IsListening) manager.Shutdown();
            DetachNetworkCallbacks();
            // Shutdown puede finalizar al siguiente frame. No permitir otro arranque antes.
            if (ownsNetwork && manager != null)
                while (manager != null && manager.ShutdownInProgress && !quitting) await Task.Yield();
            ownsNetwork = false;
            session = null;
            serverLobby = null;
            Participants = Array.Empty<CoopLobbyState.Participant>();
            Starting = LevelReady = false;
            pendingDisconnect = null;
            closing = false;
        }

        private void DetachNetworkCallbacks()
        {
            if (manager == null) { messaging = null; return; }
            if (messaging != null && manager.CustomMessagingManager == messaging)
            {
                messaging.UnregisterNamedMessageHandler(CommandMessage);
                messaging.UnregisterNamedMessageHandler(StateMessage);
            }
            messaging = null;
            if (manager.SceneManager != null) manager.SceneManager.OnSceneEvent -= OnNetworkSceneEvent;
            manager.OnServerStarted -= AttachMessaging;
            manager.OnClientStarted -= AttachMessaging;
            manager.OnClientConnectedCallback -= OnClientConnected;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
            if (manager.ConnectionApprovalCallback == ApproveConnection) manager.ConnectionApprovalCallback = null;
        }

        private void OnSessionLost() { if (!closing) pendingDisconnect = "La sala se cerró. Puedes crear o unirte a otra sala."; }
        private void OnSessionHostChanged(string host)
        {
            if (!closing && host != originalHost) pendingDisconnect = "El anfitrión salió. Esta etapa no migra la partida.";
        }

        private void Update()
        {
            if (pendingDisconnect != null && !Busy && !closing && !quitting) _ = HandleDisconnectAsync();
        }

        private async Task HandleDisconnectAsync()
        {
            string reason = pendingDisconnect;
            await LeaveAsync();
            Status = reason;
            Notify();
            if (onlineLobby && SceneManager.GetActiveScene().name != "MenuLobby" && !returnToMenu)
                InterfazGlobal.CargarEscena("MenuLobby");
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (onlineLobby && scene.name == "Nivel3_3D")
            {
                if (scene.GetRootGameObjects().Any(root => root.GetComponent<CoopStageOnePreview>() != null)) return;
                new GameObject("[CoopStageOnePreview]").AddComponent<CoopStageOnePreview>().Initialize(scene, this);
            }
            if (scene.name == "MenuScene" && !HasSession)
            {
                onlineLobby = false;
                returnToMenu = false;
            }
        }

        private void Notify() => Changed?.Invoke();
        private void OnApplicationQuit() { quitting = true; connectionCancellation?.Cancel(); }
        private void OnDestroy()
        {
            if (Instance != this) return;
            connectionCancellation?.Cancel();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            DetachNetworkCallbacks();
            Instance = null;
        }

        private void OnGUI()
        {
            if (onlineLobby || SceneManager.GetActiveScene().name != "CoopPrototype") return;
            GUILayout.BeginArea(new Rect(12, 12, 355, 290), GUI.skin.box);
            GUILayout.Label("4Die - Prototipo cooperativo online");
            GUILayout.Label("Conexión: " + (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening ? "Activa" : "Sin conectar"));
            GUILayout.Label("Jugadores NGO: " + (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer ? NetworkManager.Singleton.ConnectedClientsIds.Count.ToString() : "--"));
            GUI.enabled = !Busy;
            if (!HasSession)
            {
                if (GUILayout.Button("Crear sala (máximo 4)")) _ = CreateAsync();
                GUILayout.Label("Código para unirse:");
                joinCode = GUILayout.TextField(joinCode, 16);
                if (GUILayout.Button("Unirse con código")) _ = JoinAsync(joinCode);
            }
            else
            {
                GUILayout.Label("Código de sala: " + Code);
                if (GUILayout.Button("Salir de la sala")) _ = LeaveAsync();
            }
            GUI.enabled = true;
            GUILayout.Label(Status);
            GUILayout.EndArea();
        }
    }
}
