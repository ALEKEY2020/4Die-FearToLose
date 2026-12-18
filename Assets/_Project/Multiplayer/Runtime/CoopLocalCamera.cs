using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer
{
    /// <summary>Una vista por proceso, vinculada únicamente al avatar local; ninguna referencia a Camera.main.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class CoopLocalCamera : MonoBehaviour
    {
        public static CoopLocalCamera Instance { get; private set; }
        private CoopOnlineMotor target;
        private float yaw, pitch = 12;
        private bool captured;
        private readonly List<(Camera camera, bool enabled)> cameras = new List<(Camera, bool)>();
        private readonly List<(AudioListener listener, bool enabled)> listeners = new List<(AudioListener, bool)>();
        private readonly RaycastHit[] obstructions = new RaycastHit[32];
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        public float Yaw => yaw;
        public bool ControlsCaptured => captured && Application.isFocused && target != null;
        public CoopOnlineMotor Target => target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        public static CoopLocalCamera Create(CoopOnlineMotor owner)
        {
            if (!owner.IsOwner || !owner.IsClient) throw new InvalidOperationException("Solo el propietario crea una cámara local.");
            if (Instance != null) throw new InvalidOperationException("Ya existe una cámara cooperativa local.");
            var go = new GameObject("[CoopLocalCamera]");
            go.SetActive(false);
            SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
            var view = go.AddComponent<CoopLocalCamera>();
            Instance = view;
            view.target = owner;
            view.yaw = owner.transform.eulerAngles.y;
            var camera = go.AddComponent<Camera>();
            foreach (var original in FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (original == camera || original.gameObject.scene != owner.gameObject.scene) continue;
                view.cameras.Add((original, original.enabled));
                if (original.enabled) camera.CopyFrom(original);
                original.enabled = false;
            }
            camera.targetTexture = null;
            camera.rect = new Rect(0, 0, 1, 1);
            camera.nearClipPlane = 0.05f;
            camera.enabled = true;
            go.tag = "MainCamera";
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Include))
            {
                if (!listener.gameObject.scene.IsValid()) continue;
                view.listeners.Add((listener, listener.enabled));
                listener.enabled = false;
            }
            go.AddComponent<AudioListener>();
            go.SetActive(true);
            view.Capture(Application.isFocused);
            view.Place();
            return view;
        }

        private void Capture(bool value)
        {
            captured = value;
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
        }

        private void Update()
        {
            if (target == null) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (!Application.isFocused || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)) Capture(false);
            else if (!captured && mouse != null && mouse.leftButton.wasPressedThisFrame
                && !PointerOverUI(mouse.position.ReadValue())) Capture(true);
            if (!ControlsCaptured || mouse == null) return;
            var delta = mouse.delta.ReadValue() * (0.18f * OpcionesJuego.Sensibilidad);
            if (!CoopInputGate.Finite(delta.x) || !CoopInputGate.Finite(delta.y)) return;
            yaw = Mathf.Repeat(yaw + delta.x, 360);
            pitch = Mathf.Clamp(pitch - delta.y, -20, 60);
        }

        private void LateUpdate() { Place(); }

        private bool PointerOverUI(Vector2 position)
        {
            if (EventSystem.current == null) return false;
            uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, uiHits);
            return uiHits.Count != 0;
        }

        private void OnApplicationFocus(bool focused) { if (!focused) Capture(false); }

        private void Place()
        {
            if (target == null) return;
            var pivot = target.transform.position + Vector3.up * 1.5f;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var back = rotation * Vector3.back;
            float distance = 3.2f;
            int count = Physics.SphereCastNonAlloc(pivot, 0.2f, back, obstructions, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (obstructions[i].collider.GetComponentInParent<CoopLevelAvatar>() == null)
                    distance = Mathf.Min(distance, Mathf.Max(0.25f, obstructions[i].distance - 0.08f));
            transform.SetPositionAndRotation(pivot + back * distance, rotation);
        }

        public void Detach(CoopOnlineMotor owner)
        {
            if (target != owner) return;
            target = null;
            Capture(false);
            // Conservar la imagen durante el fundido de salida; la cámara se destruye con esta escena.
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            foreach (var item in cameras) if (item.camera != null) item.camera.enabled = item.enabled;
            foreach (var item in listeners) if (item.listener != null) item.listener.enabled = item.enabled;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
