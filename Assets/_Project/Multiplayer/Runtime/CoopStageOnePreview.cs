using System.Collections.Generic;
using System.Linq;
using System.Text;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FourDie.Multiplayer
{
    /// <summary>
    /// Aísla la partida online del modo individual y presenta el HUD cooperativo.
    /// Solo afecta instancias en ejecución y se instala en sceneLoaded, antes de Start.
    /// </summary>
    public class CoopStageOnePreview : MonoBehaviour
    {
        private CoopSessionMenu session;
        private TextMeshProUGUI status, identity, healthStatus, details, detailsHint;
        private GameObject detailsPanel;
        private readonly Dictionary<ulong, int> knownPlayers = new Dictionary<ulong, int>();
        private Button exit;
        private CoopLevelSpawnCoordinator spawning;
        private CoopLevelEnvironment environment;
        private float nextRefresh;

        public void Initialize(Scene scene, CoopSessionMenu owner)
        {
            session = owner;
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            environment = gameObject.AddComponent<CoopLevelEnvironment>();
            environment.Initialize(scene, owner);
            var guardian = gameObject.AddComponent<CoopGuardianScene>();
            guardian.Initialize(scene, owner);
            Transform spawn = null;
            var singlePlayers = new System.Collections.Generic.List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component is Laberinto3DController single)
                    {
                        spawn = single.puntoSpawn;
                        singlePlayers.Add(single.gameObject);
                    }
                    if (component is MutualManager hud)
                    {
                        if (hud.cardsContainer != null) hud.cardsContainer.gameObject.SetActive(false);
                        if (hud.timerText != null) hud.timerText.gameObject.SetActive(false);
                    }
                    if (component is Laberinto3DController || component is ThirdPersonController
                        || component is StarterAssetsInputs || component is PlayerInput || component is ControlCursorJuego
                        || component is CamaraTerceraPersonaLaberinto || component is LinternaController
                        || component is EnemigoGuardianIA || component is AnimadorGuardian
                        || component is PercepcionEnemigo || component is GridNavegacion
                        || component is PlataformaMovil || component is ZonaPeligro || component is ColeccionableCura
                        || component is MutualManager || component is BasicRigidBodyPush)
                        component.enabled = false;
                }
                foreach (CharacterController controller in root.GetComponentsInChildren<CharacterController>(true))
                    controller.enabled = false;
            }
            // Ocultar también la representación individual y sus colliders. No se destruye ningún asset.
            foreach (var player in singlePlayers) player.SetActive(false);
            if (spawn == null)
                Debug.LogError("[4Die Spawn] Falta el puntoSpawn original; no se inventará una posición.");
            spawning = gameObject.AddComponent<CoopLevelSpawnCoordinator>();
            spawning.Initialize(scene, owner, spawn != null ? (Pose?)new Pose(spawn.position, spawn.rotation) : null,
                environment, guardian);
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            UIFabrica.AsegurarEventSystem();
            var panel = CreatePanel("HudCooperativo", 444f, right: false);
            status = HudText(panel, "Estado", 27f, FontStyles.Bold);
            identity = HudText(panel, "Identidad", 22f);
            healthStatus = HudText(panel, "Salud del equipo", 21f);
            detailsHint = HudText(panel, "Teclas", 19f);
            var diagnostics = CreatePanel("DiagnosticoCooperativo", 510f, right: true);
            details = HudText(diagnostics, "Diagnostico", 18f);
            diagnostics.GetComponent<Image>().raycastTarget = false;
            detailsPanel = diagnostics.gameObject;
            detailsPanel.SetActive(false);
            exit = UIFabrica.CrearBoton("SalirOnline", panel, "Salir al menú",
                () => { _ = session.ExitToMenuAsync(); }, 36f);
            var exitLabel = exit.GetComponentInChildren<TextMeshProUGUI>();
            exitLabel.font = TMP_Settings.defaultFontAsset ?? exitLabel.font;
            exitLabel.fontSize = 21f;
            exitLabel.color = Color.white;
            session.Changed += Refresh;
            Refresh();
        }

        private RectTransform CreatePanel(string name, float width, bool right)
        {
            var panel = UIFabrica.CrearPanelVertical(name, transform, new Vector2(width, 0f), 5f);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(right ? 1f : 0f, 1f);
            panel.anchoredPosition = new Vector2(right ? -16f : 16f, -16f);
            panel.GetComponent<Image>().color = new Color(0.035f, 0.045f, 0.065f, 0.96f);
            var layout = panel.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 12);
            layout.childControlHeight = true;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return panel;
        }

        private static TextMeshProUGUI HudText(RectTransform parent, string name, float size,
            FontStyles style = FontStyles.Normal)
        {
            var text = UIFabrica.CrearTexto(name, parent, "", size);
            text.font = TMP_Settings.defaultFontAsset ?? text.font;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = new Color(0.96f, 0.97f, 1f);
            text.fontStyle = style;
            text.richText = false;
            return text;
        }

        private void Refresh()
        {
            if (status == null || session == null) return;
            var network = session.Network;
            bool connected = network != null && network.IsConnectedClient && !network.ShutdownInProgress;
            string connection = !connected ? "Sin conexión" : session.LevelReady ? "Conectado" : "Cargando";
            status.text = $"{session.Participants.Length}/{CoopLobbyState.MaxPlayers} · {connection}";
            status.color = connected && session.LevelReady ? new Color(0.60f, 1f, 0.84f) : Color.white;
            identity.text = connected
                ? $"{(session.IsHost ? "Host" : "Cliente")} #{session.LocalClientId} · {LobbyCharacterSelector.Nombres[session.SelectedCharacter]}"
                : session.Busy ? "Cerrando sesión…" : "Esperando conexión";
            RefreshHealth(connected);
            detailsHint.text = detailsPanel.activeSelf
                ? "F3 Ocultar detalles · Esc Cursor"
                : "F3 Detalles · Esc Cursor";
            if (detailsPanel.activeSelf)
            {
                string trace = session.IsHost ? $"F4 Traza de daño · {(environment.TraceDamage ? "activa" : "apagada")}\n" : "";
                details.text = trace + (session.LevelReady ? spawning.Diagnostics(includeMovement: true) : session.Status);
            }
            exit.interactable = !session.Busy;
        }

        private void RefreshHealth(bool connected)
        {
            var roster = session.Participants;
            foreach (var player in roster) knownPlayers[player.ClientId] = player.CharacterIndex;
            var avatars = spawning.Avatars;
            var text = new StringBuilder();
            foreach (var player in knownPlayers.OrderBy(p => p.Key != session.LocalClientId).ThenBy(p => p.Key))
            {
                string name = LobbyCharacterSelector.Nombres[player.Value];
                var avatar = avatars.FirstOrDefault(a => a.OwnerClientId == player.Key);
                string vitalState;
                if (!connected || !roster.Any(p => p.ClientId == player.Key)) vitalState = "Desconectado";
                else if (avatar == null || !avatar.TryGetComponent<CoopAvatarHealth>(out var health)
                    || health.Vitals.Maximum <= 0f) vitalState = "Esperando avatar";
                else
                {
                    var vitals = health.Vitals;
                    string current = vitals.Alive && vitals.Current < 0.05f ? "<0,1" : vitals.Current.ToString("0.#");
                    vitalState = vitals.Alive ? $"{current}/{vitals.Maximum:0.#} PV · Vivo" : "0 PV · Eliminado";
                }
                string label = player.Key == session.LocalClientId ? $"Tú · {name}" : $"{name} #{player.Key}";
                if (text.Length > 0) text.AppendLine();
                text.Append(label).Append(" · ").Append(vitalState);
            }
            healthStatus.text = text.ToString();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (details == null || keyboard == null || UIFabrica.EscribiendoTexto) return;
            if (keyboard.f3Key.wasPressedThisFrame)
            {
                detailsPanel.SetActive(!detailsPanel.activeSelf);
                if (!detailsPanel.activeSelf) environment.SetDamageTrace(false);
                Refresh();
            }
            if (session.IsHost && detailsPanel.activeSelf && keyboard.f4Key.wasPressedThisFrame)
            {
                environment.SetDamageTrace(!environment.TraceDamage);
                Refresh();
            }
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.25f;
                Refresh(); // Spawn/despawn y snapshot de lobby pueden llegar por canales distintos.
            }
            if (CoopLocalCamera.Instance == null)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void OnDestroy()
        {
            if (session != null) session.Changed -= Refresh;
        }
    }
}
