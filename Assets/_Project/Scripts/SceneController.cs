using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneController : MonoBehaviour
{
    public void LoadMenuLobby()
    {
        InterfazGlobal.CargarEscena("MenuLobby");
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