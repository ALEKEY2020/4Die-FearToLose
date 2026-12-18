using System;
using Unity.Netcode;
using UnityEngine;

namespace FourDie.Multiplayer
{
    /// <summary>Identidad y representación del avatar; la autoridad de movimiento reside en CoopOnlineMotor.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class CoopLevelAvatar : NetworkBehaviour
    {
        public const string ResourcePath = "CoopLevelAvatar";
        [SerializeField] private GameObject[] characterModels = Array.Empty<GameObject>();
        [SerializeField] private Avatar[] characterAvatars = Array.Empty<Avatar>();
        [SerializeField] private RuntimeAnimatorController animationController;
        private readonly NetworkVariable<int> character = new NetworkVariable<int>(-1,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<ushort> animation = new NetworkVariable<ushort>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private CoopAvatarAnimation visualAnimation;
        private CoopAnimationMotion motion;
        private Vector3 lastRenderedPosition;
        private float renderedDistance, renderedElapsed, renderedSpeed;

        public int CharacterIndex => character.Value;
        public CoopAnimationPhase AnimationPhase => CoopAnimationMotion.Phase(animation.Value);
        public float AnimationSpeed => CoopAnimationMotion.Speed(animation.Value);
        internal string AnimationDiagnostic =>
            $"{AnimationPhase} · Host {AnimationSpeed:F2} · visible {renderedSpeed:F2} m/s"
            + (visualAnimation != null ? $"\n{visualAnimation.Diagnostic}" : "");
        public bool VisualReady
        {
            get
            {
                if (visualAnimation == null || !CoopLobbyState.ValidCharacter(CharacterIndex)) return false;
                for (int i = 0; i < characterModels.Length; i++)
                    if (characterModels[i].activeSelf != (i == CharacterIndex)) return false;
                var animator = visualAnimation.Animator;
                return animator.enabled && animator.gameObject == characterModels[CharacterIndex]
                    && animator.avatar == characterAvatars[CharacterIndex] && !animator.applyRootMotion;
            }
        }

        public bool ValidateDefinition(out string error)
        {
            error = "El prefab necesita tres modelos/avatares, Animator y el motor de red configurado.";
            if (characterModels == null || characterModels.Length != 3
                || characterAvatars == null || characterAvatars.Length != 3
                || animationController == null
                || GetComponent<CoopAvatarHealth>() == null
                || GetComponent<CoopOnlineMotor>() == null || !GetComponent<CoopOnlineMotor>().HasDefinition
                || GetComponentsInChildren<NetworkObject>(true).Length != 1) return false;
            if (!CoopAvatarCollision.HasCollisionSetup(GetComponent<CharacterController>()))
            {
                error = "La cápsula necesita la capa CoopAvatar, sin contacto con su propia capa y con contacto con Default.";
                return false;
            }
            for (int i = 0; i < 3; i++)
            {
                if (characterModels[i] == null || !characterModels[i].transform.IsChildOf(transform)
                    || characterAvatars[i] == null || !characterAvatars[i].isHuman || !characterAvatars[i].isValid) return false;
                for (int j = 0; j < i; j++) if (characterModels[i] == characterModels[j]) return false;
            }
            error = "";
            return true;
        }

        public static GameObject RegisterPrefab(NetworkManager manager)
        {
            if (manager.IsListening) throw new InvalidOperationException("Registra el avatar antes de conectar NGO.");
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null || !prefab.TryGetComponent<CoopLevelAvatar>(out var definition))
                throw new InvalidOperationException("Falta Resources/CoopLevelAvatar.prefab o su componente.");
            if (!definition.ValidateDefinition(out string error)) throw new InvalidOperationException(error);
            if (!manager.NetworkConfig.Prefabs.Contains(prefab)) manager.AddNetworkPrefab(prefab);
            return prefab;
        }

        internal void ConfigureBeforeSpawn(NetworkManager manager, int index)
        {
            if (!manager.IsServer || IsSpawned || !CoopLobbyState.ValidCharacter(index))
                throw new InvalidOperationException("Solo el servidor prepara una selección válida antes del spawn.");
            // NGO 2.13.3: Reset inicializa el valor sin escribir una variable todavía no asociada a su objeto.
            character.Reset(index);
            animation.Reset(0);
        }

        public override void OnNetworkSpawn()
        {
            if (!ValidateDefinition(out string error) || !CoopLobbyState.ValidCharacter(CharacterIndex))
            {
                Debug.LogError("[4Die Spawn] " + error + " Selección: " + CharacterIndex);
                return;
            }
            name = $"CoopAvatar_Client{OwnerClientId}_Character{CharacterIndex}";
            foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            for (int i = 0; i < characterModels.Length; i++) characterModels[i].SetActive(i == CharacterIndex);
            foreach (var collider in GetComponentsInChildren<Collider>(true))
                if (collider.gameObject != gameObject) collider.enabled = false; // La cápsula raíz pertenece al motor.
            foreach (var camera in GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var listener in GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            visualAnimation = new CoopAvatarAnimation(characterModels[CharacterIndex],
                characterAvatars[CharacterIndex], animationController, animation.Value);
            lastRenderedPosition = transform.position;
            renderedDistance = renderedElapsed = renderedSpeed = 0f;
            if (IsServer) motion = new CoopAnimationMotion();
        }

        internal void RecordMovement(float planarSpeed, bool grounded, bool jumped, float dt)
        {
            if (!IsSpawned || !IsServer || motion == null) return;
            ushort sample = motion.Step(planarSpeed, grounded, jumped, dt);
            if (animation.Value != sample) animation.Value = sample;
        }

        private void Update()
        {
            if (visualAnimation != null) visualAnimation.Apply(animation.Value, Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (visualAnimation == null) return;
            Vector3 delta = transform.position - lastRenderedPosition;
            lastRenderedPosition = transform.position;
            delta.y = 0f;
            renderedDistance += delta.magnitude;
            renderedElapsed += Time.unscaledDeltaTime;
            if (renderedElapsed < 0.25f) return;
            renderedSpeed = renderedDistance / renderedElapsed;
            renderedDistance = renderedElapsed = 0f;
        }

        public override void OnNetworkDespawn()
        {
            if (visualAnimation != null && visualAnimation.Animator != null) visualAnimation.Animator.enabled = false;
            visualAnimation = null;
            motion = null;
        }
    }
}
