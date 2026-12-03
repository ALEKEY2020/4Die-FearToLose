using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Datos que se escriben en disco (4die_save.json).
/// v2: además del progreso global guarda la partida en curso (estado completo de los jugadores y escena).
/// </summary>
[Serializable]
public class ProgresoGuardado
{
    public const int VersionActual = 2;

    public int version = VersionActual;
    public int partidasCompletadas;

    [Header("Partida en curso (para 'Continuar')")]
    public bool hayPartidaEnCurso;
    public string escenaActual;
    public int personajeIndex = GameSessionManager.PersonajePorDefecto;
    public List<PlayerState> jugadores = new List<PlayerState>();
    public string fechaGuardado;

    [Header("Estado dentro del nivel (si hayPosicion = false se empieza en el spawn)")]
    public bool hayPosicion;
    public Vector3 posicion;
    public float rotacionY;
    public float tiempoRestante;
}

/// <summary>Datos que el nivel debe aplicar al cargarse tras pulsar "Continuar".</summary>
public struct DatosRestauracion
{
    public Vector3 posicion;
    public float rotacionY;
    public float tiempoRestante;
}

public class GameSessionManager : MonoBehaviour
{
    public static GameSessionManager Instance { get; private set; }

    // Única fuente persistente del personaje elegido (0=Alberto, 1=Judy, 2=Andrés).
    public const string ClavePersonaje = "PersonajeSeleccionado";
    public const int PersonajePorDefecto = 2;

    public static int LeerPersonajeGuardado()
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(ClavePersonaje, PersonajePorDefecto), 0, 2);
    }

    public static void GuardarPersonaje(int indice)
    {
        PlayerPrefs.SetInt(ClavePersonaje, Mathf.Clamp(indice, 0, 2));
        PlayerPrefs.Save();
    }

    [Header("Selección en Lobby (0=Alberto, 1=Judy, 2=Andrés)")]
    public int personajeSeleccionadoIndex = 2;

    [Header("Estado Persistente de los 3 Jugadores")]
    public List<PlayerState> jugadores = new List<PlayerState>();

    [Header("Guardado automático")]
    [Tooltip("Al entrar a cualquiera de estas escenas se guarda la partida (punto de control).")]
    public string[] escenasConGuardado = { "Nivel3_3D", "RuletaCastigo_Proto", "RuletaCastigo_3D", "Nivel5_Condena_Proto" };

    private string RutaSave => Path.Combine(Application.persistentDataPath, "4die_save.json");
    private string RutaTemp => Path.Combine(Application.persistentDataPath, "4die_save.tmp");

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        personajeSeleccionadoIndex = LeerPersonajeGuardado();

        if (jugadores == null || jugadores.Count == 0)
        {
            ReiniciarPartida();
        }
    }

    private void OnEnable()
    {
        GameEvents.OnSolicitarCambioEscena += CambiarEscena;
        GameEvents.OnJugadorEliminado += AlEliminarJugador;
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    private void OnDisable()
    {
        GameEvents.OnSolicitarCambioEscena -= CambiarEscena;
        GameEvents.OnJugadorEliminado -= AlEliminarJugador;
        SceneManager.sceneLoaded -= AlCargarEscena;
    }

    // ------------------------------------------------------------------ Partida

    public void SeleccionarPersonaje(int indice)
    {
        personajeSeleccionadoIndex = Mathf.Clamp(indice, 0, 2);
        GuardarPersonaje(personajeSeleccionadoIndex);
        ReiniciarPartida();
    }

    public void ReiniciarPartida()
    {
        string[] nombresBase = { "Alberto T.", "Judy S.", "Andrés O." };
        jugadores = new List<PlayerState>();

        // El índice 0 de la lista siempre será el jugador local ("TÚ")
        jugadores.Add(new PlayerState
        {
            playerName = $"P1 · TÚ ({nombresBase[personajeSeleccionadoIndex]})",
            currentHP = 100f
        });

        // Los otros 2 personajes pasan a ser los compañeros/rivales en el HUD
        int numeroSlot = 2;
        for (int i = 0; i < nombresBase.Length; i++)
        {
            if (i == personajeSeleccionadoIndex) continue;

            jugadores.Add(new PlayerState
            {
                playerName = $"P{numeroSlot} · {nombresBase[i]}",
                currentHP = 100f
            });
            numeroSlot++;
        }
    }

    public PlayerState GetJugadorLocal()
    {
        if (jugadores == null || jugadores.Count == 0) ReiniciarPartida();
        return jugadores[0];
    }

    public void CambiarEscena(string nombreEscena)
    {
        InterfazGlobal.CargarEscena(nombreEscena);
    }

    // ------------------------------------------------------------------ Guardado automático (SAVE)

    /// <summary>Punto de control: al entrar a un nivel se guarda el estado con el que se empieza.</summary>
    private void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (Array.IndexOf(escenasConGuardado, escena.name) < 0) return;

        // Si venimos de "Continuar", el archivo ya tiene el estado correcto (con posición): no se pisa.
        if (restauracionPendiente && escenaRestauracion == escena.name) return;

        GuardarPartida(escena.name);
    }

    /// <summary>Punto de control al entrar a un nivel: se empezará desde el spawn.</summary>
    public void GuardarPartida(string escena)
    {
        Guardar(escena, false, Vector3.zero, 0f, 0f);
    }

    /// <summary>Guardado dentro del nivel: incluye posición, rotación y tiempo restante (lo llama el nivel).</summary>
    public void GuardarEstadoEnNivel(string escena, Vector3 posicion, float rotacionY, float tiempoRestante)
    {
        Guardar(escena, true, posicion, rotacionY, tiempoRestante);
    }

    private void Guardar(string escena, bool conPosicion, Vector3 posicion, float rotacionY, float tiempoRestante)
    {
        // El lobby y la vista de carga online no sobrescriben la partida individual.
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled) return;
        ProgresoGuardado prog = CargarProgreso();
        prog.hayPartidaEnCurso = true;
        prog.escenaActual = escena;
        prog.personajeIndex = personajeSeleccionadoIndex;
        prog.jugadores = ClonarJugadores(jugadores);
        prog.fechaGuardado = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        prog.hayPosicion = conPosicion;
        prog.posicion = posicion;
        prog.rotacionY = rotacionY;
        prog.tiempoRestante = tiempoRestante;
        EscribirProgreso(prog);

        // El guardado periódico no se anuncia en consola para no llenarla de mensajes
        if (!conPosicion)
            Debug.Log($"[4Die] Partida guardada en '{escena}' (HP {GetJugadorLocal().currentHP:F0}).");
        GameEvents.NotificarPartidaGuardada(escena);
    }

    // ------------------------------------------------------------------ Restauración al continuar

    private bool restauracionPendiente;
    private string escenaRestauracion;
    private DatosRestauracion datosRestauracion;

    /// <summary>
    /// El nivel lo llama en su Start: si se acaba de continuar una partida en esta escena,
    /// devuelve la posición y el tiempo guardados (una sola vez).
    /// </summary>
    public bool TomarRestauracion(string escena, out DatosRestauracion datos)
    {
        datos = datosRestauracion;
        if (!restauracionPendiente || escenaRestauracion != escena) return false;
        restauracionPendiente = false;
        return true;
    }

    /// <summary>Al morir la partida termina: ya no se puede continuar.</summary>
    private void AlEliminarJugador(string fuente)
    {
        ProgresoGuardado prog = CargarProgreso();
        if (!prog.hayPartidaEnCurso) return;
        prog.hayPartidaEnCurso = false;
        EscribirProgreso(prog);
    }

    public void RegistrarVictoriaYGuardar()
    {
        ProgresoGuardado prog = CargarProgreso();
        prog.partidasCompletadas++;
        prog.hayPartidaEnCurso = false; // Partida terminada con éxito
        EscribirProgreso(prog);
    }

    // ------------------------------------------------------------------ Cargar (LOAD)

    public bool HayPartidaGuardada
    {
        get
        {
            ProgresoGuardado prog = CargarProgreso();
            return prog.hayPartidaEnCurso && !string.IsNullOrEmpty(prog.escenaActual)
                   && prog.jugadores != null && prog.jugadores.Count > 0;
        }
    }

    /// <summary>Restaura vida, secuelas y personaje de la partida guardada y vuelve a su escena.</summary>
    public bool ContinuarPartida()
    {
        if (!HayPartidaGuardada)
        {
            Debug.LogWarning("[4Die] No hay partida guardada para continuar.");
            return false;
        }

        ProgresoGuardado prog = CargarProgreso();
        personajeSeleccionadoIndex = Mathf.Clamp(prog.personajeIndex, 0, 2);
        jugadores = ClonarJugadores(prog.jugadores);

        restauracionPendiente = prog.hayPosicion;
        escenaRestauracion = prog.escenaActual;
        datosRestauracion = new DatosRestauracion
        {
            posicion = prog.posicion,
            rotacionY = prog.rotacionY,
            tiempoRestante = prog.tiempoRestante
        };

        Debug.Log($"[4Die] Continuando partida en '{prog.escenaActual}' (guardada {prog.fechaGuardado}).");
        InterfazGlobal.CargarEscena(prog.escenaActual);
        return true;
    }

    public ProgresoGuardado CargarProgreso()
    {
        if (!File.Exists(RutaSave)) return new ProgresoGuardado();

        try
        {
            ProgresoGuardado prog = JsonUtility.FromJson<ProgresoGuardado>(File.ReadAllText(RutaSave)) ?? new ProgresoGuardado();
            if (prog.jugadores == null) prog.jugadores = new List<PlayerState>();
            return prog; // Un archivo v1 se lee igual: los campos nuevos quedan con sus valores por defecto
        }
        catch (Exception e)
        {
            // Guardado corrupto o ilegible: empezar de cero en lugar de romper el manager.
            Debug.LogWarning($"[4Die] No se pudo leer el guardado ({RutaSave}): {e.Message}. Se usa progreso nuevo.");
            return new ProgresoGuardado();
        }
    }

    /// <summary>Escritura atómica: primero a un .tmp y luego se reemplaza el archivo real.</summary>
    private void EscribirProgreso(ProgresoGuardado prog)
    {
        prog.version = ProgresoGuardado.VersionActual;
        try
        {
            File.WriteAllText(RutaTemp, JsonUtility.ToJson(prog, true));
            if (File.Exists(RutaSave)) File.Replace(RutaTemp, RutaSave, null);
            else File.Move(RutaTemp, RutaSave);
        }
        catch (Exception e)
        {
            Debug.LogError($"[4Die] No se pudo guardar la partida: {e.Message}");
        }
    }

    /// <summary>Copia por valor para que el guardado no quede enlazado a los objetos vivos del juego.</summary>
    private static List<PlayerState> ClonarJugadores(List<PlayerState> origen)
    {
        List<PlayerState> copia = new List<PlayerState>();
        if (origen == null) return copia;
        foreach (PlayerState p in origen)
            copia.Add(JsonUtility.FromJson<PlayerState>(JsonUtility.ToJson(p)));
        return copia;
    }
}
