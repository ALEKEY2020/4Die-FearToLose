using System;

public static class GameEvents
{
    public static event Action OnEstadoJugadoresActualizado;
    public static event Action<string> OnSolicitarCambioEscena;

    public static void NotificarEstadoActualizado()
    {
        OnEstadoJugadoresActualizado?.Invoke();
    }

    public static void SolicitarCambioEscena(string nombreEscena)
    {
        OnSolicitarCambioEscena?.Invoke(nombreEscena);
    }
}