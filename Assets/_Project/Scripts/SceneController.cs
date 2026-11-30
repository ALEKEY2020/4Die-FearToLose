using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneController : MonoBehaviour
{
    public void LoadMenuLobby()
    {
        SceneManager.LoadScene("MenuLobby");
    }

    public void LoadMainMenu()
    {
        SceneManager.LoadScene("MenuScene");
    }

    // Nuevo: Botón "Iniciar Partida" dentro de MenuLobby
    public void StartLocalRun()
    {
        if (GameSessionManager.Instance != null)
        {
            GameSessionManager.Instance.ReiniciarPartida();
        }
        SceneManager.LoadScene("Nivel3_Laberinto_Proto");
    }

    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Saliendo del juego...");
    }
}