using System;
using UnityEngine;

/// <summary>
/// Opciones del jugador guardadas en PlayerPrefs: volumen, sensibilidad del ratón y pantalla completa.
/// Se aplican al arrancar el juego y cada vez que cambian (avisa con <see cref="OnCambiadas"/>).
/// </summary>
public static class OpcionesJuego
{
    private const string ClaveVolumen = "Opciones_Volumen";
    private const string ClaveSensibilidad = "Opciones_Sensibilidad";
    private const string ClavePantallaCompleta = "Opciones_PantallaCompleta";

    public const float SensibilidadMinima = 0.2f;
    public const float SensibilidadMaxima = 3f;

    /// <summary>Se dispara al cambiar cualquier opción (los sistemas interesados se actualizan solos).</summary>
    public static event Action OnCambiadas;

    public static float Volumen
    {
        get => PlayerPrefs.GetFloat(ClaveVolumen, 0.8f);
        set { PlayerPrefs.SetFloat(ClaveVolumen, Mathf.Clamp01(value)); Guardar(); }
    }

    public static float Sensibilidad
    {
        get => PlayerPrefs.GetFloat(ClaveSensibilidad, 1f);
        set { PlayerPrefs.SetFloat(ClaveSensibilidad, Mathf.Clamp(value, SensibilidadMinima, SensibilidadMaxima)); Guardar(); }
    }

    public static bool PantallaCompleta
    {
        get => PlayerPrefs.GetInt(ClavePantallaCompleta, 1) == 1;
        set { PlayerPrefs.SetInt(ClavePantallaCompleta, value ? 1 : 0); Guardar(); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AplicarAlIniciar() => Aplicar();

    public static void Aplicar()
    {
        AudioListener.volume = Volumen;
#if !UNITY_EDITOR
        // En el Editor no se toca: cambiaría el modo de la ventana del Game.
        Screen.fullScreen = PantallaCompleta;
#endif
    }

    private static void Guardar()
    {
        PlayerPrefs.Save();
        Aplicar();
        OnCambiadas?.Invoke();
    }
}
