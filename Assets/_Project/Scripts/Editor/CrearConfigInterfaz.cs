using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Crea automáticamente Assets/_Project/Resources/ConfigInterfaz.asset la primera vez que se compila,
/// asignando las fuentes de terror del proyecto. Así la interfaz creada por código usa el mismo estilo
/// que el menú sin que nadie tenga que configurar nada.
/// </summary>
[InitializeOnLoad]
public static class CrearConfigInterfaz
{
    private const string Carpeta = "Assets/_Project/Resources";
    private const string Ruta = Carpeta + "/ConfigInterfaz.asset";

    static CrearConfigInterfaz()
    {
        // Esperar a que el Editor termine de importar antes de crear assets
        EditorApplication.delayCall += CrearSiFalta;
    }

    [MenuItem("4Die/Escenas/Recrear configuración de interfaz")]
    private static void Recrear()
    {
        AssetDatabase.DeleteAsset(Ruta);
        CrearSiFalta();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<ConfigInterfaz>(Ruta);
    }

    private static void CrearSiFalta()
    {
        if (AssetDatabase.LoadAssetAtPath<ConfigInterfaz>(Ruta) != null) return;

        if (!AssetDatabase.IsValidFolder(Carpeta))
            AssetDatabase.CreateFolder("Assets/_Project", "Resources");

        ConfigInterfaz config = ScriptableObject.CreateInstance<ConfigInterfaz>();
        config.fuenteTitulos = BuscarFuente("Shadows Fright SDF");
        config.fuenteTexto = BuscarFuente("PocusPrimeraDistorted SDF");

        AssetDatabase.CreateAsset(config, Ruta);
        AssetDatabase.SaveAssets();
        Debug.Log($"[4Die] Creado {Ruta} con las fuentes del proyecto.");
    }

    private static TMP_FontAsset BuscarFuente(string nombre)
    {
        foreach (string guid in AssetDatabase.FindAssets($"\"{nombre}\" t:TMP_FontAsset"))
        {
            TMP_FontAsset fuente = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (fuente != null && fuente.name == nombre) return fuente;
        }
        Debug.LogWarning($"[4Die] No se encontró la fuente '{nombre}'; se usará la fuente por defecto de TextMeshPro.");
        return null;
    }
}
