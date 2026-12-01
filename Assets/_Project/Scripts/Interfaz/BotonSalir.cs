using UnityEngine;
using UnityEngine.UI;

/// <summary>Botón SALIR del menú principal: cierra el juego (en el Editor detiene el Play).</summary>
[RequireComponent(typeof(Button))]
public class BotonSalir : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Salir);
    }

    private void Salir()
    {
        Debug.Log("[4Die] Saliendo del juego...");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
