using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menú 4Die > Escenas > Conectar botones del menú principal.
/// Añade BotonOpciones a "Btn_Opciones" y BotonSalir a "Btn_Salir" en la escena abierta (MenuScene).
/// </summary>
public static class ConectarBotonesMenu
{
    [MenuItem("4Die/Escenas/Conectar botones del menú principal")]
    private static void Conectar()
    {
        int conectados = 0;
        conectados += Conectar<BotonOpciones>("Btn_Opciones");
        conectados += Conectar<BotonSalir>("Btn_Salir");

        if (conectados == 0)
        {
            EditorUtility.DisplayDialog("4Die",
                "No se encontraron los botones 'Btn_Opciones' ni 'Btn_Salir'. Abre MenuScene y vuelve a intentarlo.", "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[4Die] Botones del menú conectados ({conectados}). Guarda la escena con Ctrl + S.");
    }

    private static int Conectar<T>(string nombre) where T : Component
    {
        foreach (Button boton in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (boton.name != nombre) continue;
            if (boton.GetComponent<T>() == null) Undo.AddComponent<T>(boton.gameObject);
            return 1;
        }
        return 0;
    }
}
