using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneController : MonoBehaviour
{
    private void Start()
    {
        // Se añade en ejecución: no altera los botones ni las referencias de MenuScene.
        if (gameObject.scene.name != "MenuScene") return;
        foreach (UnityEngine.UI.Button button in FindObjectsByType<UnityEngine.UI.Button>())
        {
            if (button.name != "Btn_Jugar") continue;
            if (button.transform.parent.Find("BtnMultijugador") != null) return;
            var online = UIFabrica.CrearBoton("BtnMultijugador", button.transform.parent,
                "MULTIJUGADOR 2–4", FourDie.Multiplayer.CoopSessionMenu.OpenOnlineLobby);
            var rect = (RectTransform)online.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(440f, 74f);
            rect.anchoredPosition = new Vector2(-60f, 60f);
            break;
        }
    }

    // Botón "Jugar": el video de introducción (se puede omitir) y después el lobby
    public void LoadMenuLobby()
    {
        VideoIntro.Reproducir(() => InterfazGlobal.CargarEscena("MenuLobby"));
    }

    public void LoadMainMenu()
    {
        InterfazGlobal.CargarEscena("MenuScene");
    }

    // Nuevo: Botón "Iniciar Partida" dentro de MenuLobby
    public void StartLocalRun()
    {
        if (GameSessionManager.Instance != null)
        {
            GameSessionManager.Instance.ReiniciarPartida();
        }
        InterfazGlobal.CargarEscena("Nivel3_3D");
    }

    // Botón "Continuar": retoma la última partida guardada (vida, secuelas y nivel)
    public void ContinueRun()
    {
        if (GameSessionManager.Instance != null)
            GameSessionManager.Instance.ContinuarPartida();
    }

    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Saliendo del juego...");
    }
}
