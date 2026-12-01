using System;
using UnityEngine;

/// <summary>
/// Event Manager central del juego (patrón Observador).
/// Los sistemas no se conocen entre sí: quien produce algo lo ANUNCIA aquí y quien
/// necesita reaccionar se SUSCRIBE (en OnEnable) y se desuscribe (en OnDisable).
///
/// Mapa de eventos (emisor → suscriptores):
///   OnSolicitarCambioEscena  Niveles, Lobby            → GameSessionManager
///   OnRuido                  Laberinto3DController     → PercepcionEnemigo
///   OnEstadoEnemigoCambiado  EnemigoGuardianIA         → (depuración / HUD)
///   OnJugadorDaniado         Laberinto3D, Condena      → MutualManager (parpadeo de tarjeta)
///   OnJugadorEliminado       Laberinto3D, Condena      → GameSessionManager (cierra la partida guardada)
///   OnMetaAlcanzada          Laberinto3DController     → (HUD / audio)
///   OnPruebaSuperada         Laberinto3D, Condena      → InterfazGlobal (pantalla "PRUEBA SUPERADA")
///   OnJugadorEliminado       (además)                  → InterfazGlobal (pantalla "ELIMINADO")
///   OnImpactoCristal         Laberinto3DController     → PoolEsquirlasCristal (efecto con Object Pooling)
///   OnColeccionableRecogido  ColeccionableCura         → MutualManager (parpadeo verde de tarjeta)
///   OnPartidaGuardada        GameSessionManager        → (HUD / depuración)
///   OnEstadoJugadoresActualizado  Ruleta               → (HUD)
/// </summary>
public static class GameEvents
{
    // ---------------------------------------------------------------- Flujo de escenas
    public static event Action<string> OnSolicitarCambioEscena;

    public static void SolicitarCambioEscena(string nombreEscena)
    {
        // Si no hay GameSessionManager escuchando (p. ej. al dar Play directo en un nivel
        // desde el Editor), se carga la escena igualmente para no quedarse colgado.
        if (OnSolicitarCambioEscena != null)
            OnSolicitarCambioEscena.Invoke(nombreEscena);
        else
            InterfazGlobal.CargarEscena(nombreEscena);
    }

    // ---------------------------------------------------------------- Jugador
    /// <summary>(cantidad de daño, vida restante, fuente del daño)</summary>
    public static event Action<float, float, string> OnJugadorDaniado;
    /// <summary>(fuente que lo eliminó)</summary>
    public static event Action<string> OnJugadorEliminado;
    /// <summary>(tiempo restante al llegar)</summary>
    public static event Action<float> OnMetaAlcanzada;
    public static event Action OnEstadoJugadoresActualizado;

    public static void NotificarJugadorDaniado(float cantidad, float vidaRestante, string fuente)
        => OnJugadorDaniado?.Invoke(cantidad, vidaRestante, fuente);

    public static void NotificarJugadorEliminado(string fuente)
        => OnJugadorEliminado?.Invoke(fuente);

    public static void NotificarMetaAlcanzada(float tiempoRestante)
        => OnMetaAlcanzada?.Invoke(tiempoRestante);

    /// <summary>(nombre de la prueba superada)</summary>
    public static event Action<string> OnPruebaSuperada;

    public static void NotificarPruebaSuperada(string prueba)
        => OnPruebaSuperada?.Invoke(prueba);

    public static void NotificarEstadoActualizado()
        => OnEstadoJugadoresActualizado?.Invoke();

    // ---------------------------------------------------------------- Entorno
    /// <summary>(punto del impacto, normal de la superficie, material de la pared)</summary>
    public static event Action<Vector3, Vector3, Material> OnImpactoCristal;

    public static void NotificarImpactoCristal(Vector3 punto, Vector3 normal, Material material)
        => OnImpactoCristal?.Invoke(punto, normal, material);

    /// <summary>(tipo de coleccionable, vida curada)</summary>
    public static event Action<string, float> OnColeccionableRecogido;

    public static void NotificarColeccionableRecogido(string tipo, float valor)
        => OnColeccionableRecogido?.Invoke(tipo, valor);

    // ---------------------------------------------------------------- IA
    /// <summary>Ruido en una posición con un radio de alcance (lo escuchan los enemigos).</summary>
    public static event Action<Vector3, float> OnRuido;
    /// <summary>Un enemigo cambió de estado en su FSM (nombre del enemigo, nombre del estado).</summary>
    public static event Action<string, string> OnEstadoEnemigoCambiado;

    public static void EmitirRuido(Vector3 posicion, float radio)
        => OnRuido?.Invoke(posicion, radio);

    public static void NotificarEstadoEnemigo(string enemigo, string estado)
        => OnEstadoEnemigoCambiado?.Invoke(enemigo, estado);

    // ---------------------------------------------------------------- Persistencia
    /// <summary>(nombre de la escena guardada)</summary>
    public static event Action<string> OnPartidaGuardada;

    public static void NotificarPartidaGuardada(string escena)
        => OnPartidaGuardada?.Invoke(escena);
}
