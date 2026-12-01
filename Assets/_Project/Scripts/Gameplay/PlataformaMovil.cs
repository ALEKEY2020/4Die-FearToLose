using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plataforma que va y vuelve entre su posición inicial y un desplazamiento, con aceleración suave
/// y una pausa en cada extremo. Transporta a los personajes con CharacterController que estén encima.
///
/// Orden de ejecución adelantado: la plataforma se mueve ANTES que el controlador del jugador, así el
/// jugador recibe el desplazamiento de la plataforma en el mismo frame y no se "resbala".
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(BoxCollider))]
public class PlataformaMovil : MonoBehaviour
{
    [Header("Recorrido")]
    [Tooltip("Desplazamiento desde la posición inicial hasta el otro extremo (en el espacio del mundo).")]
    public Vector3 desplazamiento = new Vector3(0f, 0f, 6f);
    [Tooltip("Velocidad media en m/s.")]
    public float velocidad = 2f;
    [Tooltip("Pausa en cada extremo, en segundos.")]
    public float pausaEnExtremos = 1f;
    [Tooltip("Desfase inicial del ciclo (0-1), para que varias plataformas no vayan sincronizadas.")]
    [Range(0f, 1f)] public float desfase = 0f;

    [Header("Pasajeros")]
    [Tooltip("Altura de la zona sobre la plataforma donde se detecta a quien va encima.")]
    public float alturaDeteccion = 0.3f;

    private Vector3 puntoA;
    private Vector3 puntoB;
    private float t;            // 0 = en A, 1 = en B
    private int sentido = 1;
    private float pausa;
    private BoxCollider caja;
    private readonly Collider[] encontrados = new Collider[8];
    private readonly HashSet<CharacterController> pasajeros = new HashSet<CharacterController>();

    private void Awake()
    {
        caja = GetComponent<BoxCollider>();
        puntoA = transform.position;
        puntoB = puntoA + desplazamiento;
        t = desfase;

        // Kinematic: la mueve el script, no la física, pero así el motor sabe que es un objeto móvil.
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    private void Update()
    {
        // 1) Quién está encima ANTES de moverse
        DetectarPasajeros();

        // 2) Mover la plataforma
        Vector3 anterior = transform.position;
        Avanzar(Time.deltaTime);
        Vector3 delta = transform.position - anterior;
        if (delta.sqrMagnitude <= 0f) return;

        // La física de Unity no ve el nuevo sitio de la plataforma hasta el siguiente paso físico.
        // Sin esto, el CharacterController choca contra la posición "vieja" y el personaje tiembla.
        Physics.SyncTransforms();

        // 3) Arrastrar a los pasajeros con el mismo desplazamiento
        foreach (CharacterController cc in pasajeros)
        {
            if (cc == null || !cc.enabled) continue;

            // El jugador se mueve con un método propio para que los empujones de la plataforma
            // no cuenten como choques contra las paredes de cristal.
            Laberinto3DController jugador = cc.GetComponent<Laberinto3DController>();
            if (jugador != null) jugador.MoverConPlataforma(delta);
            else cc.Move(delta);
        }
    }

    private void Avanzar(float dt)
    {
        if (pausa > 0f)
        {
            pausa -= dt;
            return;
        }

        float distancia = Mathf.Max(0.01f, desplazamiento.magnitude);
        t += sentido * (velocidad / distancia) * dt;

        if (t >= 1f) { t = 1f; sentido = -1; pausa = pausaEnExtremos; }
        else if (t <= 0f) { t = 0f; sentido = 1; pausa = pausaEnExtremos; }

        // SmoothStep: arranca y frena suave en los extremos
        transform.position = Vector3.Lerp(puntoA, puntoB, Mathf.SmoothStep(0f, 1f, t));
    }

    private void DetectarPasajeros()
    {
        pasajeros.Clear();

        // Caja fina justo encima de la superficie superior del BoxCollider
        Vector3 tamano = Vector3.Scale(caja.size, transform.lossyScale);
        Vector3 centroSuperior = transform.TransformPoint(caja.center) + transform.up * (tamano.y * 0.5f + alturaDeteccion * 0.5f);
        Vector3 mitad = new Vector3(tamano.x * 0.5f, alturaDeteccion * 0.5f, tamano.z * 0.5f);

        int n = Physics.OverlapBoxNonAlloc(centroSuperior, mitad, encontrados, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            CharacterController cc = encontrados[i] as CharacterController;
            if (cc == null) cc = encontrados[i].GetComponentInParent<CharacterController>();
            if (cc != null) pasajeros.Add(cc);
        }
    }

    private void OnDrawGizmos()
    {
        Vector3 a = Application.isPlaying ? puntoA : transform.position;
        Vector3 b = Application.isPlaying ? puntoB : transform.position + desplazamiento;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawWireCube(b, Vector3.Scale(GetComponent<BoxCollider>().size, transform.lossyScale));
    }
}
