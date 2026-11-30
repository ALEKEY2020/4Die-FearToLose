using UnityEngine;

public class LobbyLocalBridge : MonoBehaviour
{
    public void IniciarPartidaLocal()
    {
        if (GameSessionManager.Instance != null)
        {
            GameSessionManager.Instance.ReiniciarPartida();
        }
        GameEvents.SolicitarCambioEscena("Nivel3_Laberinto_Proto");
    }

    public void VolverAlMenu()
    {
        GameEvents.SolicitarCambioEscena("MenuScene");
    }
}