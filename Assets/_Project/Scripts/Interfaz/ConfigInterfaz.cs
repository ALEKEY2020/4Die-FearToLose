using TMPro;
using UnityEngine;

/// <summary>
/// Estilo visual común de la interfaz creada por código (fundidos, títulos, pausa, opciones).
/// El asset vive en Assets/_Project/Resources/ConfigInterfaz.asset y se crea solo en el Editor
/// (ver Editor/CrearConfigInterfaz.cs), con las fuentes de terror del proyecto ya asignadas.
/// </summary>
[CreateAssetMenu(fileName = "ConfigInterfaz", menuName = "4Die/Configuración de interfaz")]
public class ConfigInterfaz : ScriptableObject
{
    public const string RutaResources = "ConfigInterfaz";

    [Header("Fuentes")]
    public TMP_FontAsset fuenteTitulos;   // Shadows Fright (la del título del menú)
    public TMP_FontAsset fuenteTexto;     // PocusPrimeraDistorted (la de los botones del menú)

    [Header("Colores")]
    public Color colorPanel = new Color(0.04f, 0.04f, 0.06f, 0.94f);
    public Color colorBoton = new Color(0.13f, 0.13f, 0.13f, 1f);
    public Color colorBotonHover = new Color(0.55f, 0.08f, 0.08f, 1f);
    public Color colorTexto = new Color(0.85f, 0.85f, 0.85f, 1f);
    public Color colorAcento = new Color(0.85f, 0.12f, 0.12f, 1f);
    public Color colorVictoria = new Color(0.35f, 0.95f, 0.65f, 1f);

    private static ConfigInterfaz cache;

    /// <summary>Config cargada de Resources; si no existe, una por defecto (fuente estándar de TMP).</summary>
    public static ConfigInterfaz Actual
    {
        get
        {
            if (cache != null) return cache;
            cache = Resources.Load<ConfigInterfaz>(RutaResources);
            if (cache == null) cache = CreateInstance<ConfigInterfaz>();
            return cache;
        }
    }

    public TMP_FontAsset FuenteTitulos => fuenteTitulos != null ? fuenteTitulos : TMP_Settings.defaultFontAsset;
    public TMP_FontAsset FuenteTexto => fuenteTexto != null ? fuenteTexto : TMP_Settings.defaultFontAsset;
}
