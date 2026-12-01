using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class ProgresoGuardado
{
    public int version = 1;
    public int partidasCompletadas;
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
    }

    private void OnDisable()
    {
        GameEvents.OnSolicitarCambioEscena -= CambiarEscena;
    }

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
        SceneManager.LoadScene(nombreEscena);
    }

    public void RegistrarVictoriaYGuardar()
    {
        ProgresoGuardado prog = CargarProgreso();
        prog.partidasCompletadas++;
        prog.version = 1;

        string json = JsonUtility.ToJson(prog, true);
        File.WriteAllText(RutaTemp, json);

        if (File.Exists(RutaSave)) File.Replace(RutaTemp, RutaSave, null);
        else File.Move(RutaTemp, RutaSave);
    }

    public ProgresoGuardado CargarProgreso()
    {
        if (!File.Exists(RutaSave)) return new ProgresoGuardado();

        try
        {
            return JsonUtility.FromJson<ProgresoGuardado>(File.ReadAllText(RutaSave)) ?? new ProgresoGuardado();
        }
        catch (Exception e)
        {
            // Guardado corrupto o ilegible: empezar de cero en lugar de romper el manager.
            Debug.LogWarning($"[4Die] No se pudo leer el guardado ({RutaSave}): {e.Message}. Se usa progreso nuevo.");
            return new ProgresoGuardado();
        }
    }
}