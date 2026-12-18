using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer
{
    /// <summary>Lee los componentes individuales antes de desactivarlos y usa sus colliders en el Host.</summary>
    public sealed class CoopLevelEnvironment : MonoBehaviour
    {
        private readonly List<ZonaPeligro> zones = new List<ZonaPeligro>();
        private readonly List<ColeccionableCura> pickups = new List<ColeccionableCura>();
        private readonly Dictionary<Collider, uint> zoneBits = new Dictionary<Collider, uint>();
        private readonly Dictionary<Collider, uint> pickupBits = new Dictionary<Collider, uint>();
        private Collider[] overlaps = new Collider[16];
        private PhysicsScene world;
        private int contactMask;
        private CoopSessionMenu session;
        private CoopLevelPickupState pickupState;
        private uint hidden;

        internal string ConfigurationError { get; private set; }
        internal bool TraceDamage { get; private set; }
        internal float CrystalImpact { get; private set; }
        internal float CrystalPerSecond { get; private set; }
        internal float CrystalFriction { get; private set; }
        private float crystalNoiseRadius;
        internal event Action<CoopAvatarHealth, float> CrystalNoise;
        internal bool Running => session != null && session.Playing
            && session.Network != null && session.Network.IsServer && !session.Network.ShutdownInProgress;

        internal void Initialize(Scene scene, CoopSessionMenu owner)
        {
            session = owner;
            world = scene.GetPhysicsScene();
            Laberinto3DController rules = null;
            try
            {
                // Las dos builds usan el mismo orden de jerarquía para asignar bits a los vendajes originales.
                foreach (var root in scene.GetRootGameObjects().OrderBy(o => o.transform.GetSiblingIndex()))
                {
                    if (rules == null) rules = root.GetComponentInChildren<Laberinto3DController>(true);
                    foreach (var zone in root.GetComponentsInChildren<ZonaPeligro>())
                        Add(zone, zones, zoneBits);
                    foreach (var pickup in root.GetComponentsInChildren<ColeccionableCura>())
                        Add(pickup, pickups, pickupBits);
                }
                if (rules == null) throw new InvalidOperationException("Faltan las reglas originales del laberinto.");
                CrystalImpact = rules.impactDamage;
                CrystalPerSecond = rules.damagePerSecond;
                CrystalFriction = rules.crystalFrictionMultiplier;
                crystalNoiseRadius = rules.radioRuidoImpacto;
            }
            catch (InvalidOperationException ex)
            {
                ConfigurationError = ex.Message;
            }
        }

        private void Add<T>(T source, List<T> catalogue, Dictionary<Collider, uint> bits) where T : Behaviour
        {
            if (!source.isActiveAndEnabled) return;
            var collider = source.GetComponent<Collider>();
            if (catalogue.Count >= 32 || collider == null || !collider.enabled || !collider.isTrigger
                || bits.ContainsKey(collider))
                throw new InvalidOperationException($"Collider o catálogo cooperativo inválido: {source.name}.");
            bits.Add(collider, 1u << catalogue.Count);
            catalogue.Add(source);
            contactMask |= 1 << source.gameObject.layer;
        }

        internal void SpawnPickupState()
        {
            var prefab = Resources.Load<GameObject>(CoopLevelPickupState.ResourcePath);
            var instance = Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(instance, gameObject.scene);
            var networkObject = instance.GetComponent<Unity.Netcode.NetworkObject>();
            try { networkObject.Spawn(destroyWithScene: true); }
            catch
            {
                if (networkObject.IsSpawned) networkObject.Despawn(true);
                else Destroy(instance);
                throw;
            }
        }

        internal void Bind(CoopLevelPickupState state)
        {
            pickupState = state;
            ApplyVisibility();
        }

        internal void ReportCrystalImpact(CoopAvatarHealth source)
        {
            if (Running && source.IsSpawned && source.IsServer) CrystalNoise?.Invoke(source, crystalNoiseRadius);
        }

        internal void SetDamageTrace(bool enabled)
        {
            TraceDamage = enabled;
            if (!enabled || !Running) return;
            foreach (var zone in zones)
                Debug.Log($"[4Die Zona] {zone.name} · posición {zone.transform.position:F2}"
                    + $" · {zone.danioPorSegundo:F2} PV/s · instantánea={zone.eliminarAlInstante}", zone);
        }

        private void LateUpdate() => ApplyVisibility();

        private void ApplyVisibility()
        {
            if (pickupState == null || !pickupState.IsSpawned) return;
            uint next = pickupState.Consumed;
            if (next == hidden) return;
            for (int i = 0; i < pickups.Count; i++)
                if (pickups[i] != null && ((next ^ hidden) & (1u << i)) != 0)
                    pickups[i].gameObject.SetActive((next & (1u << i)) == 0);
            hidden = next;
        }

        internal void Sample(CoopAvatarHealth health, CharacterController body, float dt)
        {
            if (!Running || !health.IsSpawned || !health.IsServer || !health.Alive
                || body == null || body.gameObject != health.gameObject || !body.enabled) return;
            Vector3 center = body.transform.TransformPoint(body.center);
            Vector3 axis = Vector3.up * Mathf.Max(0f, body.height * 0.5f - body.radius);
            int count = FindContacts(world, center - axis, center + axis, body.radius, contactMask, ref overlaps);

            uint touchingZones = 0, touchingPickups = 0;
            for (int i = 0; i < count; i++)
            {
                var collider = overlaps[i];
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                if (zoneBits.TryGetValue(collider, out uint zone)) touchingZones |= zone;
                if (pickupBits.TryGetValue(collider, out uint pickup)) touchingPickups |= pickup;
            }

            for (int i = 0; health.Alive && i < zones.Count; i++)
                if ((touchingZones & (1u << i)) != 0)
                    health.DamageZone(i, zones[i], dt);
            if (pickupState == null) return;
            for (int i = 0; health.Alive && i < pickups.Count; i++)
                if ((touchingPickups & (1u << i)) != 0 && pickupState.TryConsume(i))
                    health.Heal(pickups[i].curacion);
        }

        public static int FindContacts(PhysicsScene world, Vector3 start, Vector3 end, float radius,
            int mask, ref Collider[] buffer)
        {
            if (buffer == null || buffer.Length == 0) buffer = new Collider[16];
            while (true)
            {
                int count = world.OverlapCapsule(start, end, radius, buffer, mask, QueryTriggerInteraction.Collide);
                if (count < buffer.Length) return count;
                Array.Resize(ref buffer, buffer.Length * 2);
            }
        }
    }
}
