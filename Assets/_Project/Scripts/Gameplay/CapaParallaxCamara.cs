using UnityEngine;

/// <summary>
/// Paralaje en el mundo 3D: el objeto sigue a la cámara una fracción de su movimiento.
///   factor 0   → se queda quieto (objeto normal del escenario)
///   factor 0.8 → se mueve casi con la cámara: parece estar muy lejos (montañas, luna, siluetas)
///   factor 1   → se mueve igual que la cámara (como un cielo infinito)
/// Útil para fondos lejanos alrededor del laberinto.
/// </summary>
public class CapaParallaxCamara : MonoBehaviour
{
    [Range(0f, 1f)] public float factor = 0.8f;
    [Tooltip("Si se desmarca, solo hay paralaje en horizontal (X/Z).")]
    public bool seguirAltura = false;
    public Transform camara;

    private Vector3 posicionInicial;
    private Vector3 camaraInicial;

    private void Start()
    {
        if (camara == null && Camera.main != null) camara = Camera.main.transform;
        posicionInicial = transform.position;
        if (camara != null) camaraInicial = camara.position;
    }

    private void LateUpdate()
    {
        if (camara == null) return;
        Vector3 delta = (camara.position - camaraInicial) * factor;
        if (!seguirAltura) delta.y = 0f;
        transform.position = posicionInicial + delta;
    }
}
