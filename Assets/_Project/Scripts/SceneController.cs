using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneController : MonoBehaviour
{
    // Método para cargar la escena del Lobby al hacer clic en Jugar
    public void LoadMenuLobby()
    {
        SceneManager.LoadScene("MenuLobby");
    }

    // Método para volver al menú principal (por si lo necesitas en el lobby)
    public void LoadMainMenu()
    {
        SceneManager.LoadScene("MainMenu");
    }

    // Método para cerrar el juego (útil para el botón Salir)
    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Saliendo del juego...");
    }
}