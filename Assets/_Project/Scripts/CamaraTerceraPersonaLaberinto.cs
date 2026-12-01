using UnityEngine;
using UnityEngine.InputSystem;

public class CamaraTerceraPersonaLaberinto : MonoBehaviour
{
    [Header("Objetivo")]
    public Transform objetivo;                // Arrastra aquí JugadorLaberinto
    public Vector3 offsetPivote = new Vector3(0f, 1.5f, 0f); // Altura de los hombros/cabeza

    [Header("Distancia y Rotación")]
    public float distancia = 3.2f;            // Distancia detrás del personaje (ideal para pasillos)
    public float sensibilidadMouse = 0.18f;
    public float minPitch = -20f;
    public float maxPitch = 45f;

    [Header("Colisión con Paredes del Laberinto")]
    public float radioColision = 0.25f;
    public LayerMask capasObstaculos = ~0;    // Por defecto detecta todas las capas

    private float yaw = 0f;
    private float pitch = 12f;

    void Start()
    {
        if (objetivo != null)
            yaw = objetivo.eulerAngles.y;

        // Bloquear cursor al centro mientras juegas (pulsa ESC para liberarlo)
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (objetivo == null) return;

        // Permitir liberar/bloquear el cursor con Escape o clic
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Rotación con el ratón
        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            yaw += delta.x * sensibilidadMouse;
            pitch -= delta.y * sensibilidadMouse;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        Quaternion rotacion = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivote = objetivo.position + offsetPivote;
        Vector3 direccionAtras = rotacion * Vector3.back;

        // Evitar que la cámara atraviese las paredes de cristal
        float distanciaFinal = distancia;
        if (Physics.SphereCast(pivote, radioColision, direccionAtras, out RaycastHit hit, distancia, capasObstaculos, QueryTriggerInteraction.Ignore))
        {
            // Ignorar el collider del propio jugador
            if (!hit.transform.IsChildOf(objetivo) && hit.transform != objetivo)
            {
                distanciaFinal = Mathf.Max(0.6f, hit.distance - 0.1f);
            }
        }

        transform.position = pivote + direccionAtras * distanciaFinal;
        transform.rotation = rotacion;
    }

    private void OnDestroy()
    {
        // Liberar cursor al cambiar a la Ruleta o al Menú
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}