using UnityEngine;

public class LobbyLocalBridge : MonoBehaviour
{
    // Conecta este método al evento OnClick() de los botones de Alberto (0), Judy (1) y Andrés (2)
    public void SeleccionarPersonaje(int indice)
    {
        PlayerPrefs.SetInt("PersonajeSeleccionado", indice);
        PlayerPrefs.Save();

        if (GameSessionManager.Instance != null)
        {
            GameSessionManager.Instance.personajeSeleccionadoIndex = indice;
        }
    }

    public void IniciarPartidaLocal()
    {
        int indiceGuardado = PlayerPrefs.GetInt("PersonajeSeleccionado", 0);

        if (GameSessionManager.Instance != null)
        {
            GameSessionManager.Instance.ReiniciarPartida();
            GameSessionManager.Instance.personajeSeleccionadoIndex = indiceGuardado;
        }

        GameEvents.SolicitarCambioEscena("Nivel3_3D");
    }

    public void VolverAlMenu()
    {
        GameEvents.SolicitarCambioEscena("MenuScene");
    }
}