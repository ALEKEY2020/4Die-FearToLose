using System;
using Unity.Netcode;
using UnityEngine;

namespace FourDie.Multiplayer
{
    public struct CoopVitals : INetworkSerializable, IEquatable<CoopVitals>
    {
        public float Current;
        public float Maximum;
        public bool Alive => Current > 0f;

        public CoopVitals(float current, float maximum)
        {
            Current = current;
            Maximum = maximum;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Current);
            serializer.SerializeValue(ref Maximum);
        }

        public bool Equals(CoopVitals other) => Current == other.Current && Maximum == other.Maximum;
    }

    [RequireComponent(typeof(NetworkObject))]
    public sealed class CoopAvatarHealth : NetworkBehaviour
    {
        private readonly NetworkVariable<CoopVitals> vitals = new NetworkVariable<CoopVitals>(default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private CoopLevelEnvironment environment;
        private CoopCrystalContact crystal;
        private readonly CoopZoneExposure[] zones = new CoopZoneExposure[32];
        private GameObject crystalSource;
        private bool sampling, touchedCrystal;
        private ulong movementStep;
        private int applications;
        private DamageTrace lastDamage;

        private struct DamageTrace
        {
            public GameObject Source;
            public string Kind;
            public ulong Step;
            public int Index;
            public float Before, After, Amount, Exposure, Dt;

            public override string ToString()
            {
                string source = Source != null ? Source.name : "origen fuera de escena";
                return $"{Kind} · {source} · PV {Before:F3}→{After:F3} · calculado {Amount:F3}"
                    + $" · exp. {Exposure:F3}s · dt {Dt:F3}s · paso {Step} #{Index}";
            }
        }

        public CoopVitals Vitals => vitals.Value;
        public bool Alive => Vitals.Alive;
        internal string DamageDiagnostic => lastDamage.Kind == null ? "" :
            $"{lastDamage.Kind} · {(lastDamage.Source != null ? lastDamage.Source.name : "—")}"
            + $" · {lastDamage.Before:F1}→{lastDamage.After:F1} PV";
        internal float CrystalSpeed => crystal.Active && environment != null ? environment.CrystalFriction : 1f;
        private bool CanAffect => IsSpawned && IsServer && Alive && environment != null && environment.Running;

        internal void ConfigureBeforeSpawn(NetworkManager manager, CoopLevelEnvironment source)
        {
            if (!manager.IsServer || IsSpawned || source == null) throw new InvalidOperationException("Salud inicial sin Host.");
            float maximum = new PlayerState().maxHP;
            if (!CoopHealthRules.PositiveFinite(maximum)) throw new InvalidOperationException("Vida máxima individual inválida.");
            environment = source;
            vitals.Reset(new CoopVitals(maximum, maximum));
        }

        public override void OnNetworkSpawn()
        {
            if (IsClient && !IsServer) vitals.OnValueChanged += TraceReplicatedElimination;
        }

        private void TraceReplicatedElimination(CoopVitals before, CoopVitals after)
        {
            if (before.Alive && !after.Alive)
                Debug.Log($"[4Die PV réplica] avatar #{OwnerClientId} · PV {before.Current:F3}→{after.Current:F3}", this);
        }

        internal void BeginMovement()
        {
            movementStep++;
            applications = 0;
            touchedCrystal = false;
            sampling = CanAffect;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!sampling || touchedCrystal || hit.collider == null || hit.collider.gameObject.scene != gameObject.scene
                || !hit.collider.CompareTag("CristalPeligro")) return;
            touchedCrystal = true;
            crystalSource = hit.collider.gameObject;
        }

        internal void EndMovement(CharacterController body, float dt)
        {
            bool wasSampling = sampling;
            sampling = false;
            if (!wasSampling || !CanAffect) return;
            bool impact = touchedCrystal && !crystal.Active;
            float amount = crystal.Step(touchedCrystal, dt, environment.CrystalImpact, environment.CrystalPerSecond);
            Damage(amount, crystalSource, impact ? "Impacto de cristal" : "Contacto de cristal", crystal.Exposure, dt);
            if (impact && Alive) environment.ReportCrystalImpact(this);
            if (Alive) environment.Sample(this, body, dt);
        }

        internal void DamageZone(int index, ZonaPeligro zone, float dt)
        {
            if (!CanAffect || !zones[index].TrySample(movementStep, dt)) return;
            bool instant = zone.eliminarAlInstante;
            Damage(CoopHealthRules.ZoneDamage(Vitals.Current, instant, zone.danioPorSegundo, dt),
                zone.gameObject, instant ? "Zona instantánea" : "Zona continua", zones[index].Seconds, dt);
        }

        internal void Damage(float amount, GameObject source, string kind, float exposure = 0f, float dt = 0f)
        {
            if (!CanAffect) return;
            float before = Vitals.Current;
            float after = CoopHealthRules.Damage(before, amount);
            if (after == before) return;
            lastDamage = new DamageTrace
            {
                Source = source, Kind = kind, Step = movementStep, Index = ++applications,
                Before = before, After = after, Amount = amount, Exposure = exposure, Dt = dt
            };
            SetCurrent(after);
            if (after == 0f || environment.TraceDamage)
                Debug.Log($"[4Die Daño] avatar #{OwnerClientId} · {(after == 0f ? "ELIMINADO · " : "")}{lastDamage}", this);
        }

        internal void Heal(float amount)
        {
            if (CanAffect) SetCurrent(CoopHealthRules.Heal(Vitals.Current, Vitals.Maximum, amount));
        }

        private void SetCurrent(float current)
        {
            if (current != Vitals.Current) vitals.Value = new CoopVitals(current, Vitals.Maximum);
        }

        public override void OnNetworkDespawn()
        {
            vitals.OnValueChanged -= TraceReplicatedElimination;
            sampling = touchedCrystal = false;
            crystal = default;
            crystalSource = null;
            lastDamage = default;
            movementStep = 0;
            applications = 0;
            Array.Clear(zones, 0, zones.Length);
            environment = null;
        }
    }
}
