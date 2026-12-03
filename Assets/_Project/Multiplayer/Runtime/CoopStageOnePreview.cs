using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FourDie.Multiplayer
{
    /// <summary>
    /// Límite de la primera etapa: carga la escena original con NGO, sin ejecutar
    /// sus reglas individuales como si ya fueran cooperativas. Solo afecta instancias
    /// en ejecución y se instala en sceneLoaded, antes de Start.
    /// </summary>
    public class CoopStageOnePreview : MonoBehaviour
    {
        private CoopSessionMenu session;
        private TextMeshProUGUI status;
        private Button exit;

        public void Initialize(Scene scene, CoopSessionMenu owner)
        {
            session = owner;
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component is Laberinto3DController || component is ThirdPersonController
                        || component is StarterAssetsInputs || component is PlayerInput || component is ControlCursorJuego
                        || component is CamaraTerceraPersonaLaberinto || component is LinternaController
                        || component is EnemigoGuardianIA || component is PercepcionEnemigo || component is GridNavegacion
                        || component is PlataformaMovil || component is ZonaPeligro || component is ColeccionableCura
                        || component is MutualManager || component is BasicRigidBodyPush)
                        component.enabled = false;
                }
                foreach (CharacterController controller in root.GetComponentsInChildren<CharacterController>(true))
                    controller.enabled = false;
            }
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            gameObject.AddComponent<GraphicRaycaster>();
            UIFabrica.AsegurarEventSystem();
            var panel = UIFabrica.CrearPanelVertical("TransicionOnline", transform, new Vector2(940f, 410f), 24f);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            var title = UIFabrica.CrearTexto("Titulo", panel, "SALA CONECTADA", 62f, true);
            UIFabrica.AsignarAlto(title.gameObject, 80f);
            status = UIFabrica.CrearTexto("Estado", panel, "", 28f);
            UIFabrica.AsignarAlto(status.gameObject, 140f);
            exit = UIFabrica.CrearBoton("SalirOnline", panel, "SALIR AL MENÚ", () => { _ = session.ExitToMenuAsync(); });
            session.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            if (status == null || session == null) return;
            status.text = session.LevelReady
                ? $"{session.Participants.Length} jugadores cargaron el laberinto.\nLa simulación cooperativa del nivel se integrará en la siguiente etapa."
                : "Esperando a que todos terminen de cargar el laberinto...";
            exit.interactable = !session.Busy;
        }

        private void LateUpdate()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            if (session != null) session.Changed -= Refresh;
        }
    }
}
