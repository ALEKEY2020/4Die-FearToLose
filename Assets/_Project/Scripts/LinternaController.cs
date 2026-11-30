using UnityEngine;
using UnityEngine.InputSystem;

public class LinternaController : MonoBehaviour
{
    [Header("Referencias")]
    public Light luzLinterna;

    [Header("Opciones")]
    public bool encendidaAlInicio = true;

    private void Start()
    {
        if (luzLinterna != null)
        {
            luzLinterna.enabled = encendidaAlInicio;
        }
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (luzLinterna != null)
            {
                luzLinterna.enabled = !luzLinterna.enabled;
            }
        }
    }
}