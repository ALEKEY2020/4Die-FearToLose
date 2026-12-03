using UnityEngine;

public class LobbyLocalBridge : MonoBehaviour
{
    // Conecta este método al evento OnClick() de los botones de Alberto (0), Judy (1) y Andrés (2)
    public void SeleccionarPersonaje(int indice)
    {
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled)
        {
            FourDie.Multiplayer.CoopSessionMenu.Instance.SelectCharacter(indice);
            return;
        }
        if (GameSessionManager.Instance != null)
            GameSessionManager.Instance.SeleccionarPersonaje(indice);
        else
            GameSessionManager.GuardarPersonaje(indice);
    }

    public void IniciarPartidaLocal()
    {
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled) return;
        int indiceGuardado = GameSessionManager.LeerPersonajeGuardado();

        if (GameSessionManager.Instance != null)
        {
            // Asigna el índice y luego reinicia la partida, para que el HUD use el personaje correcto.
            GameSessionManager.Instance.SeleccionarPersonaje(indiceGuardado);
        }

        GameEvents.SolicitarCambioEscena("Nivel3_3D");
    }

    public void VolverAlMenu()
    {
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled)
        {
            _ = FourDie.Multiplayer.CoopSessionMenu.Instance.ExitToMenuAsync();
            return;
        }
        GameEvents.SolicitarCambioEscena("MenuScene");
    }
}
