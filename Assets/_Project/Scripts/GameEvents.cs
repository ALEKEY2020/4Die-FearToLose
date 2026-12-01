using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameEvents
{
    public static event Action OnEstadoJugadoresActualizado;
    public static event Action<string> OnSolicitarCambioEscena;

    /// <summary>Ruido en una posición con un radio de alcance (lo escuchan los enemigos).</summary>
    public static event Action<Vector3, float> OnRuido;

    /// <summary>Un enemigo cambió de estado en su FSM (nombre del enemigo, nombre del estado).</summary>
    public static event Action<string, string> OnEstadoEnemigoCambiado;

    public static void NotificarEstadoActualizado()
    {
        OnEstadoJugadoresActualizado?.Invoke();
    }

    public static void SolicitarCambioEscena(string nombreEscena)
    {
        // Si no hay GameSessionManager escuchando (p. ej. al dar Play directo en un nivel
        // desde el Editor), se carga la escena igualmente para no quedarse colgado.
        if (OnSolicitarCambioEscena != null)
            OnSolicitarCambioEscena.Invoke(nombreEscena);
        else
            SceneManager.LoadScene(nombreEscena);
    }

    public static void EmitirRuido(Vector3 posicion, float radio)
    {
        OnRuido?.Invoke(posicion, radio);
    }

    public static void NotificarEstadoEnemigo(string enemigo, string estado)
    {
        OnEstadoEnemigoCambiado?.Invoke(enemigo, estado);
    }
}
