using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Ambientación de terror de la Sala de Contención, aplicada al cargar la escena:
/// fondo negro, niebla oscura, luz ambiente casi nula y la luz direccional fría y tenue,
/// para que solo destaquen los focos de los personajes.
/// Se añade sola desde <see cref="LobbyCharacterSelector"/>; para ajustar los valores de forma
/// permanente, añade este componente a mano al objeto del selector y edítalo en el Inspector.
/// </summary>
public class LobbyAmbientacion : MonoBehaviour
{
    [Header("Fondo y niebla")]
    public Color colorFondo = new Color(0.01f, 0.01f, 0.015f);
    public bool niebla = true;
    public Color colorNiebla = new Color(0.02f, 0.025f, 0.035f);
    [Range(0f, 0.3f)] public float densidadNiebla = 0.07f;

    [Header("Luz")]
    public Color luzAmbiente = new Color(0.05f, 0.055f, 0.07f);
    [Range(0f, 2f)] public float intensidadDireccional = 0.12f;
    public Color colorDireccional = new Color(0.55f, 0.65f, 0.9f);

    private void Start()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = colorFondo;
        }

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = luzAmbiente;

        RenderSettings.fog = niebla;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorNiebla;
        RenderSettings.fogDensity = densidadNiebla;

        foreach (Light luz in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (luz.type != LightType.Directional) continue;
            luz.intensity = intensidadDireccional;
            luz.color = colorDireccional;
        }
    }
}
