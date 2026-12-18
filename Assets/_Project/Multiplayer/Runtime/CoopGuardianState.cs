using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace FourDie.Multiplayer
{
    public struct CoopGuardianSnapshot : INetworkSerializable, IEquatable<CoopGuardianSnapshot>
    {
        public byte State, Speed;
        public ulong Target;
        public uint Strike, HitCount;
        public float LastDamage;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref State);
            serializer.SerializeValue(ref Speed);
            serializer.SerializeValue(ref Target);
            serializer.SerializeValue(ref Strike);
            serializer.SerializeValue(ref HitCount);
            serializer.SerializeValue(ref LastDamage);
        }

        public bool Equals(CoopGuardianSnapshot other) => State == other.State && Speed == other.Speed
            && Target == other.Target && Strike == other.Strike && HitCount == other.HitCount
            && LastDamage == other.LastDamage;
    }

    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform))]
    public sealed class CoopGuardianState : NetworkBehaviour, EnemigoGuardianIA.IContextoGuardian
    {
        internal const string ResourcePath = "CoopGuardianState";
        private readonly NetworkVariable<CoopGuardianSnapshot> snapshot = new NetworkVariable<CoopGuardianSnapshot>(
            new CoopGuardianSnapshot { Target = CoopGuardianRules.NoTarget }, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private readonly CoopGuardianCandidate[] candidates = new CoopGuardianCandidate[CoopLobbyState.MaxPlayers];
        private readonly CoopAvatarHealth[] bodies = new CoopAvatarHealth[CoopLobbyState.MaxPlayers];
        private CoopGuardianScene scene;
        private CoopLevelSpawnCoordinator roster;
        private CoopLevelEnvironment environment;
        private CoopAvatarHealth target, noiseSource;
        private CoopAvatarHealth unreachable;
        private float retryAt;
        private Vector3 noisePosition;
        private CoopGuardianStrike strike;
        private uint hitCount, displayedStrike;
        private float damage;
        private byte displayedState = byte.MaxValue;

        public bool Simulando => IsSpawned && IsServer && scene != null && scene.Session != null
            && scene.Session.Playing && !NetworkManager.ShutdownInProgress;
        internal CoopGuardianSnapshot Snapshot => snapshot.Value;

        internal static void RegisterPrefab(NetworkManager manager)
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null || !prefab.TryGetComponent<CoopGuardianState>(out _)
                || !prefab.TryGetComponent<NetworkTransform>(out var replication)
                || replication.AuthorityMode != NetworkTransform.AuthorityModes.Server)
                throw new InvalidOperationException("Falta el prefab de sincronización del Guardián.");
            if (!manager.NetworkConfig.Prefabs.Contains(prefab)) manager.AddNetworkPrefab(prefab);
        }

        internal void ConfigureHost(CoopGuardianScene level, CoopLevelSpawnCoordinator players, CoopLevelEnvironment effects)
        {
            scene = level;
            roster = players;
            environment = effects;
        }

        public override void OnNetworkSpawn()
        {
            BindScene();
            if (!IsServer || scene == null) return;
            scene.Guardian.OnGolpeIniciado += BeginStrike;
            environment.CrystalNoise += HearCrystal;
        }

        private bool BindScene()
        {
            if (scene == null) scene = FindAnyObjectByType<CoopGuardianScene>();
            if (scene == null || scene.Guardian == null || scene.Visual == null) return false;
            scene.State = this;
            return true;
        }

        private bool Eligible(CoopAvatarHealth health) => health != null && health.IsSpawned && health.Alive
            && health.gameObject.scene == scene.gameObject.scene
            && NetworkManager.ConnectedClients.TryGetValue(health.OwnerClientId, out var client)
            && client.PlayerObject == health.NetworkObject;

        public bool Sensar(PercepcionEnemigo sensor)
        {
            if (!Simulando) return false;
            if (Time.time >= retryAt || !Eligible(unreachable)) unreachable = null;
            if (!Eligible(target)) target = null;
            if (target == unreachable) target = null;
            bool pursuing = scene.Guardian.EstadoActual == EnemigoGuardianIA.TipoEstado.Perseguir
                || scene.Guardian.EstadoActual == EnemigoGuardianIA.TipoEstado.Atacar;
            ulong current = pursuing && target != null ? target.OwnerClientId : CoopGuardianRules.NoTarget;
            int count = 0;
            foreach (var avatar in roster.ServerAvatars)
            {
                if (count >= candidates.Length) break;
                if (avatar == null || !avatar.TryGetComponent<CoopAvatarHealth>(out var health) || !Eligible(health)
                    || health == unreachable)
                    continue;
                float distance = Vector3.Distance(sensor.transform.position, health.transform.position);
                bodies[count] = health;
                candidates[count++] = new CoopGuardianCandidate(health.OwnerClientId, distance, true,
                    sensor.PuedeVer(health.transform, distance), sensor.PuedeOir(health.GetComponent<CharacterController>(), distance));
            }
            int seen = CoopGuardianRules.Select(candidates, count, current, sight: true);
            int heard = CoopGuardianRules.Select(candidates, count, current, sight: false);
            if (seen >= 0) target = bodies[seen];
            Vector3? sound = heard >= 0 ? bodies[heard].transform.position : (Vector3?)null;
            if (noiseSource != unreachable && Eligible(noiseSource)) sound = noisePosition;
            noiseSource = null;
            float range = target != null ? Vector3.Distance(sensor.transform.position, target.transform.position) : float.MaxValue;
            sensor.PresentarPercepcion(target != null ? target.transform : null, seen >= 0, range, sound);
            return count > 0;
        }

        private void HearCrystal(CoopAvatarHealth source, float radius)
        {
            if (!Simulando || !Eligible(source)) return;
            Vector3 position = source.transform.position;
            if ((position - scene.Guardian.transform.position).sqrMagnitude > radius * radius) return;
            noiseSource = source;
            noisePosition = position;
        }

        private void BeginStrike()
        {
            if (Simulando) strike.Begin(target != null ? target.OwnerClientId : CoopGuardianRules.NoTarget);
        }

        public bool IgnorarEnVision(Collider collider)
        {
            return collider != null && collider.TryGetComponent<CoopAvatarHealth>(out var body) && !Eligible(body);
        }

        public void RutaInaccesible(Transform objective)
        {
            if (!Simulando || !Eligible(target) || target.transform != objective) return;
            unreachable = target;
            retryAt = Time.time + scene.Guardian.tiempoBusqueda;
        }

        public void AplicarGolpe(Transform objective, float amount, float reach)
        {
            if (!Simulando) return;
            bool eligible = Eligible(target) && target.transform == objective;
            float distance = eligible ? Vector3.Distance(scene.Guardian.transform.position, objective.position) : float.MaxValue;
            bool visible = eligible && scene.Guardian.Percepcion.PuedeVer(objective, distance);
            ulong id = eligible ? target.OwnerClientId : CoopGuardianRules.NoTarget;
            if (!strike.Resolve(id, visible, distance, reach)) return;
            float hp = target.Vitals.Current;
            target.Damage(amount, scene.Guardian.gameObject, "Ataque del Guardián");
            damage = hp - target.Vitals.Current;
            if (damage > 0f) hitCount++;
        }

        private void LateUpdate()
        {
            if (!IsSpawned || (scene == null && !BindScene()) || scene.Guardian == null) return;
            var guardian = scene.Guardian;
            if (IsServer)
            {
                if (!Simulando) return;
                transform.SetPositionAndRotation(guardian.transform.position, guardian.transform.rotation);
                bool engaged = guardian.EstadoActual == EnemigoGuardianIA.TipoEstado.Perseguir
                    || guardian.EstadoActual == EnemigoGuardianIA.TipoEstado.Atacar;
                var next = new CoopGuardianSnapshot
                {
                    State = (byte)guardian.EstadoActual,
                    Speed = (byte)Mathf.Clamp(Mathf.RoundToInt(guardian.VelocidadActual * 20f), 0, 255),
                    Target = engaged && Eligible(target) ? target.OwnerClientId : CoopGuardianRules.NoTarget,
                    Strike = strike.Sequence,
                    HitCount = hitCount,
                    LastDamage = damage
                };
                if (!next.Equals(snapshot.Value)) snapshot.Value = next;
            }
            else guardian.transform.SetPositionAndRotation(transform.position, transform.rotation);

            var current = snapshot.Value;
            var state = (EnemigoGuardianIA.TipoEstado)current.State;
            bool attacking = state == EnemigoGuardianIA.TipoEstado.Atacar;
            scene.Visual.MostrarMovimiento(current.Speed / 20f, attacking);
            if (displayedState != current.State) guardian.ActualizarLuz(state);
            if (displayedStrike != current.Strike && attacking) scene.Visual.MostrarGolpe(guardian.preparacionAtaque);
            displayedStrike = current.Strike;
            displayedState = current.State;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && scene != null)
            {
                if (scene.Guardian != null) scene.Guardian.OnGolpeIniciado -= BeginStrike;
                if (environment != null) environment.CrystalNoise -= HearCrystal;
                scene.StopHost();
            }
            if (scene != null && scene.State == this) scene.State = null;
            target = noiseSource = unreachable = null;
        }
    }
}
