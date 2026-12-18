using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer
{
    /// <summary>Una aparición transaccional por carga completa; el cliente solo observa los objetos NGO.</summary>
    public sealed class CoopLevelSpawnCoordinator : MonoBehaviour
    {
        private CoopSessionMenu session;
        private Scene level;
        private CoopLevelEnvironment environment;
        private CoopGuardianScene guardian;
        private Pose? origin;
        private bool attempted;
        private readonly Dictionary<ulong, CoopLevelAvatar> owned = new Dictionary<ulong, CoopLevelAvatar>();
        public string SpawnError { get; private set; } = "";

        public void Initialize(Scene scene, CoopSessionMenu owner, Pose? spawn, CoopLevelEnvironment levelEnvironment,
            CoopGuardianScene levelGuardian)
        {
            level = scene;
            session = owner;
            origin = spawn;
            environment = levelEnvironment;
            guardian = levelGuardian;
            session.Changed += Reconcile;
            Reconcile();
        }

        private void Reconcile()
        {
            var manager = session.Network;
            if (!session.Playing || manager == null || !manager.IsServer || manager.ShutdownInProgress) return;
            var live = new HashSet<ulong>(session.Participants.Select(p => p.ClientId));
            foreach (ulong id in owned.Keys.Where(id => !live.Contains(id)).ToArray())
            {
                Despawn(owned[id]);
                owned.Remove(id);
            }
            if (attempted) return; // Las notificaciones repetidas y las salidas nunca vuelven a generar avatares.
            attempted = true;
            try
            {
                var roster = session.Participants;
                if (!CoopAvatarSpawnRules.ValidateStart(roster, manager.ConnectedClientsIds.ToArray(), out string error))
                    throw new InvalidOperationException(error);
                var prefab = Resources.Load<GameObject>(CoopLevelAvatar.ResourcePath);
                if (prefab == null || !manager.NetworkConfig.Prefabs.Contains(prefab))
                    throw new InvalidOperationException("El prefab no se registró antes de conectar.");
                if (!origin.HasValue) throw new InvalidOperationException("Falta el puntoSpawn original del nivel.");
                if (!string.IsNullOrEmpty(environment.ConfigurationError))
                    throw new InvalidOperationException(environment.ConfigurationError);
                if (!string.IsNullOrEmpty(guardian.ConfigurationError))
                    throw new InvalidOperationException(guardian.ConfigurationError);
                if (!CoopSpawnPlacement.TryFind(level, origin.Value.position, origin.Value.rotation, roster.Length, out var poses))
                    throw new InvalidOperationException("No hay suficientes posiciones seguras y conectadas al spawn original.");
                foreach (var player in roster)
                    if (manager.ConnectedClients[player.ClientId].PlayerObject != null)
                        throw new InvalidOperationException($"Cliente {player.ClientId} ya tiene un PlayerObject.");
                for (int i = 0; i < roster.Length; i++)
                {
                    var instance = Instantiate(prefab, poses[i].position, poses[i].rotation);
                    var avatar = instance.GetComponent<CoopLevelAvatar>();
                    owned.Add(roster[i].ClientId, avatar); // Registrar antes de Spawn permite deshacer un fallo parcial.
                    SceneManager.MoveGameObjectToScene(instance, level);
                    avatar.ConfigureBeforeSpawn(manager, roster[i].CharacterIndex);
                    avatar.GetComponent<CoopAvatarHealth>().ConfigureBeforeSpawn(manager, environment);
                    avatar.NetworkObject.SpawnAsPlayerObject(roster[i].ClientId, true);
                }
                if (!Validate(out string validation) || !ValidateInitialPlacement(out validation))
                    throw new InvalidOperationException(validation);
                guardian.Spawn(this, environment);
                environment.SpawnPickupState();
                Debug.Log("[4Die Spawn] PASS: cantidad, propietarios, PlayerObjects y personajes correctos.\n" + Diagnostics());
            }
            catch (Exception ex)
            {
                SpawnError = ex.Message;
                guardian.Despawn();
                foreach (var avatar in owned.Values) Despawn(avatar);
                owned.Clear();
                Debug.LogError("[4Die Spawn] Se cancela la aparición: " + SpawnError);
                session.AbortLevelSpawn(SpawnError);
            }
        }

        public CoopLevelAvatar[] Avatars => FindObjectsByType<CoopLevelAvatar>()
            .Where(a => a.IsSpawned && a.gameObject.scene == level).OrderBy(a => a.OwnerClientId).ToArray();
        internal IEnumerable<CoopLevelAvatar> ServerAvatars => owned.Values;

        public bool Validate(out string error)
        {
            var manager = session.Network;
            if (manager == null || !manager.IsConnectedClient || manager.LocalClient == null)
            { error = "Esperando una conexión activa de NGO."; return false; }
            var avatars = Avatars;
            if (!CoopAvatarSpawnRules.ValidateSnapshot(session.Participants, avatars.Select(a =>
                    new CoopAvatarSpawnRules.Avatar(a.OwnerClientId, a.NetworkObjectId, a.CharacterIndex,
                        a.NetworkObject.IsPlayerObject, a.VisualReady)).ToArray(), out error)) return false;
            foreach (var avatar in avatars)
            {
                if (avatar.GetComponent<CoopOnlineMotor>() == null || !avatar.GetComponent<CoopOnlineMotor>().Ready)
                { error = "El motor de un avatar no terminó de inicializarse."; return false; }
                if (!avatar.TryGetComponent<CoopAvatarHealth>(out var health) || health.Vitals.Maximum <= 0f)
                { error = "La salud de un avatar no terminó de inicializarse."; return false; }
                if (manager.IsServer && (!manager.ConnectedClients.TryGetValue(avatar.OwnerClientId, out var client)
                    || client.PlayerObject != avatar.NetworkObject))
                { error = "El PlayerObject de NGO no coincide con el propietario."; return false; }
                if (avatar.IsOwner && manager.LocalClient.PlayerObject != avatar.NetworkObject)
                { error = "El PlayerObject local no coincide con el avatar observado."; return false; }
            }
            return true;
        }

        // Se ejecuta una sola vez antes del primer FixedUpdate; saltar no invalida luego el roster.
        private bool ValidateInitialPlacement(out string error)
        {
            error = "";
            var avatars = Avatars;
            foreach (var avatar in avatars)
                if (!CoopSpawnPlacement.IsClear(avatar.transform.position)
                    || !CoopSpawnPlacement.IsSupported(level, avatar.transform.position)
                    || avatars.Any(other => other != avatar && Vector3.Distance(other.transform.position,
                        avatar.transform.position) < CoopSpawnPlacement.Radius * 2f + 0.2f))
                { error = "Se detectó una aparición obstruida o superpuesta."; return false; }
            return true;
        }

        public bool ValidateMovement(out string error)
        {
            if (!Validate(out error)) return false;
            foreach (var avatar in Avatars)
            {
                var motor = avatar.GetComponent<CoopOnlineMotor>();
                var replication = avatar.GetComponent<NetworkTransform>();
                if (motor == null || !motor.Ready || !motor.isActiveAndEnabled || motor.Body == null
                    || !CoopAvatarCollision.HasCollisionSetup(motor.Body)
                    || motor.Body.enabled != avatar.IsServer || (avatar.IsServer && !motor.GuardsTransformRequests)
                    || replication == null || replication.AuthorityMode != NetworkTransform.AuthorityModes.Server
                    || (!avatar.IsOwner && motor.LocalView != null))
                { error = "Motor, colisiones, autoridad o vista remota incorrectos."; return false; }
            }
            var view = CoopLocalCamera.Instance;
            if (view == null || view.Target == null || !view.Target.IsOwner
                || FindObjectsByType<CoopLocalCamera>().Length != 1
                || FindObjectsByType<Camera>().Count(c => c.enabled && c.gameObject.scene == level) != 1
                || FindObjectsByType<AudioListener>().Count(a => a.enabled) != 1
                || FindObjectsByType<NetworkManager>().Length != 1)
            { error = "La cámara, AudioListener o NetworkManager local no es único."; return false; }
            if (FindObjectsByType<Laberinto3DController>(FindObjectsInactive.Include)
                .Any(player => player.gameObject.scene == level && player.gameObject.activeInHierarchy))
            { error = "El jugador individual original debe permanecer inactivo."; return false; }
            return true;
        }

        public string Diagnostics(bool includeMovement = false)
        {
            var avatars = Avatars;
            var text = new StringBuilder();
            text.AppendLine($"Cliente local: {session.LocalClientId} · {(session.IsHost ? "HOST" : "CLIENTE")}");
            text.AppendLine($"Avatares detectados: {avatars.Length}/{session.Participants.Length}");
            if (includeMovement)
            {
                text.Append($"Frame local {Time.unscaledDeltaTime * 1000:F1} ms");
                var network = session.Network;
                if (network != null && network.IsConnectedClient && !network.IsServer)
                {
                    ulong id = network.GetTransportIdFromClientId(NetworkManager.ServerClientId);
                    if (id != ulong.MaxValue)
                        text.Append($" · RTT {network.NetworkConfig.NetworkTransport.GetCurrentRtt(id)} ms");
                }
                text.AppendLine();
            }
            if (includeMovement && guardian != null && guardian.State != null && guardian.State.IsSpawned)
            {
                var state = guardian.State.Snapshot;
                var objective = avatars.FirstOrDefault(a => a.OwnerClientId == state.Target);
                string distance = objective != null
                    ? $"#{state.Target} · {Vector3.Distance(guardian.Guardian.transform.position, objective.transform.position):F1} m"
                    : "sin objetivo";
                text.AppendLine($"Guardián · {(EnemigoGuardianIA.TipoEstado)state.State} · {distance}");
                text.AppendLine($"Golpes iniciados {state.Strike} · aciertos {state.HitCount} · último {state.LastDamage:0.#} PV");
            }
            foreach (var player in session.Participants)
            {
                var avatar = avatars.FirstOrDefault(a => a.OwnerClientId == player.ClientId);
                string model = LobbyCharacterSelector.Nombres[player.CharacterIndex];
                string role = player.ClientId == NetworkManager.ServerClientId ? "Host" : "Cliente";
                string local = player.ClientId == session.LocalClientId ? " (tú)" : "";
                text.AppendLine($"{role} #{player.ClientId}{local} · {model}");
                text.AppendLine(avatar == null ? "Esperando avatar"
                    : $"Objeto {avatar.NetworkObjectId} · {avatar.transform.position:F1}");
                if (includeMovement && avatar != null && avatar.TryGetComponent<CoopOnlineMotor>(out var motor))
                {
                    text.AppendLine(avatar.AnimationDiagnostic);
                    if (avatar.IsOwner) text.AppendLine($"Espacio detectado: {motor.LocalJumpPresses}");
                    if (avatar.IsServer)
                    {
                        text.AppendLine(motor.InputDiagnostic);
                        text.AppendLine(motor.ServerJumpDiagnostic);
                        if (avatar.TryGetComponent<CoopAvatarHealth>(out var health) && health.DamageDiagnostic.Length > 0)
                            text.AppendLine(health.DamageDiagnostic);
                    }
                }
            }
            text.AppendLine(Validate(out string error) ? "Avatares y propietarios verificados" : error);
            if (!string.IsNullOrEmpty(SpawnError)) text.AppendLine(SpawnError);
            return text.ToString();
        }

        private static void Despawn(CoopLevelAvatar avatar)
        {
            if (avatar == null) return;
            if (avatar.IsSpawned && avatar.IsServer) avatar.NetworkObject.Despawn(true);
            else if (!avatar.IsSpawned) Destroy(avatar.gameObject);
        }

        private void OnDestroy()
        {
            if (session != null) session.Changed -= Reconcile;
            var manager = session != null ? session.Network : null;
            if (manager != null && manager.IsListening && manager.IsServer && !manager.ShutdownInProgress)
                foreach (var avatar in owned.Values) Despawn(avatar);
            owned.Clear();
        }
    }
}
