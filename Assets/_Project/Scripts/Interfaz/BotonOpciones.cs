using UnityEngine;
using UnityEngine.UI;

/// <summary>Botón OPCIONES del menú principal: abre el panel de opciones global. Sin configurar nada en el OnClick.</summary>
[RequireComponent(typeof(Button))]
public class BotonOpciones : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            if (InterfazGlobal.Instancia != null) InterfazGlobal.Instancia.Opciones.Abrir();
        });
    }
}
