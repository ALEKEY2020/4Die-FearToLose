using System;
using UnityEngine;

/// <summary>
/// Fase SENSAR del enemigo: visión (cono + línea de visión) y oído (pasos del jugador y ruidos emitidos por eventos).
/// No decide nada: solo deja los datos listos para que <see cref="EnemigoGuardianIA"/> piense.
/// </summary>
public class PercepcionEnemigo : MonoBehaviour
{
    [Header("Visión")]
    public float radioVision = 12f;
    [Range(10f, 360f)] public float anguloVision = 110f;
    public float alturaOjos = 1.6f;
    public float alturaObjetivo = 1.2f;              // Punto del jugador al que se mira (pecho)
    public LayerMask capasBloqueanVision = ~0;

    [Header("Oído")]
    public float radioOidoCaminando = 5f;
    public float radioOidoCorriendo = 10f;
    public float velocidadMinimaRuido = 0.5f;         // Por debajo de esto el jugador no hace ruido
    public float velocidadCorrer = 4f;                // A partir de aquí se considera que corre

    // ---- Resultado de la última percepción (lectura para la fase PENSAR)
    public bool VeJugador { get; private set; }
    public bool OyoRuido { get; private set; }
    public Vector3 UltimaPosicionVista { get; private set; }
    public Vector3 UltimoRuido { get; private set; }
    public float DistanciaJugador { get; private set; } = float.MaxValue;
    public Transform Jugador => jugador;

    private Transform jugador;
    private CharacterController controladorJugador;
    private bool ruidoPendiente;
    private Vector3 posicionRuidoPendiente;
    private readonly RaycastHit[] golpesVision = new RaycastHit[8];
    internal Predicate<Collider> IgnorarEnVision { private get; set; }

    public void Configurar(Transform objetivo)
    {
        jugador = objetivo;
        controladorJugador = objetivo != null ? objetivo.GetComponent<CharacterController>() : null;
    }

    private void OnEnable()
    {
        GameEvents.OnRuido += AlEscucharRuido;
    }

    private void OnDisable()
    {
        GameEvents.OnRuido -= AlEscucharRuido;
    }

    /// <summary>Ruido emitido por cualquier sistema del juego (impacto contra cristal, etc.).</summary>
    private void AlEscucharRuido(Vector3 posicion, float radio)
    {
        if ((posicion - transform.position).sqrMagnitude <= radio * radio)
        {
            ruidoPendiente = true;
            posicionRuidoPendiente = posicion;
        }
    }

    public void Sensar()
    {
        VeJugador = false;
        OyoRuido = false;

        if (jugador != null)
        {
            DistanciaJugador = Vector3.Distance(transform.position, jugador.position);
            VeJugador = PuedeVer(jugador, DistanciaJugador);
            if (VeJugador) UltimaPosicionVista = jugador.position;

            // Pasos del jugador: más ruido si corre. Los pasos se oyen a través de las paredes.
            if (PuedeOir(controladorJugador, DistanciaJugador))
            {
                OyoRuido = true;
                UltimoRuido = jugador.position;
            }
        }

        if (ruidoPendiente)
        {
            OyoRuido = true;
            UltimoRuido = posicionRuidoPendiente;
            ruidoPendiente = false;
        }
    }

    internal void PresentarPercepcion(Transform objetivo, bool visible, float distancia, Vector3? ruido)
    {
        Configurar(objetivo);
        VeJugador = visible;
        DistanciaJugador = distancia;
        if (visible) UltimaPosicionVista = objetivo.position;
        OyoRuido = ruido.HasValue;
        if (ruido.HasValue) UltimoRuido = ruido.Value;
    }

    internal bool PuedeOir(CharacterController cuerpo, float distancia)
    {
        if (cuerpo == null) return false;
        Vector3 v = cuerpo.velocity;
        float velocidad = new Vector2(v.x, v.z).magnitude;
        float radio = velocidad >= velocidadCorrer ? radioOidoCorriendo : radioOidoCaminando;
        return velocidad > velocidadMinimaRuido && distancia <= radio;
    }

    internal bool PuedeVer(Transform jugador, float distancia)
    {
        if (jugador == null || distancia > radioVision) return false;

        Vector3 ojos = transform.position + Vector3.up * alturaOjos;
        Vector3 objetivo = jugador.position + Vector3.up * alturaObjetivo;
        Vector3 haciaJugador = objetivo - ojos;

        // 1) Dentro del cono de visión (en el plano horizontal)
        Vector3 plano = new Vector3(haciaJugador.x, 0f, haciaJugador.z);
        if (plano.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, plano) > anguloVision * 0.5f)
            return false;

        // 2) Línea de visión: lo primero que toca el rayo (sin contarse a sí mismo) debe ser el jugador
        int n = Physics.RaycastNonAlloc(ojos, haciaJugador.normalized, golpesVision, haciaJugador.magnitude + 0.5f,
                                        capasBloqueanVision, QueryTriggerInteraction.Ignore);
        // El modo online puede tener más cápsulas sobre el rayo que el búfer inicial.
        var golpes = n == golpesVision.Length && IgnorarEnVision != null
            ? Physics.RaycastAll(ojos, haciaJugador.normalized, haciaJugador.magnitude + 0.5f,
                capasBloqueanVision, QueryTriggerInteraction.Ignore)
            : golpesVision;
        if (golpes != golpesVision) n = golpes.Length;
        float masCercano = float.MaxValue;
        Transform primero = null;
        for (int i = 0; i < n; i++)
        {
            Transform t = golpes[i].transform;
            if (t == transform || t.IsChildOf(transform)) continue;
            if (IgnorarEnVision != null && IgnorarEnVision(golpes[i].collider)) continue;
            if (golpes[i].distance < masCercano)
            {
                masCercano = golpes[i].distance;
                primero = t;
            }
        }
        return primero != null && (primero == jugador || primero.IsChildOf(jugador));
    }


    private void OnDrawGizmosSelected()
    {
        Vector3 ojos = transform.position + Vector3.up * alturaOjos;

        // Cono de visión
        Gizmos.color = VeJugador ? Color.red : Color.yellow;
        Vector3 izq = Quaternion.Euler(0f, -anguloVision * 0.5f, 0f) * transform.forward;
        Vector3 der = Quaternion.Euler(0f, anguloVision * 0.5f, 0f) * transform.forward;
        Gizmos.DrawLine(ojos, ojos + izq * radioVision);
        Gizmos.DrawLine(ojos, ojos + der * radioVision);
        const int segmentos = 16;
        Vector3 anterior = ojos + izq * radioVision;
        for (int i = 1; i <= segmentos; i++)
        {
            float a = -anguloVision * 0.5f + anguloVision * i / segmentos;
            Vector3 p = ojos + Quaternion.Euler(0f, a, 0f) * transform.forward * radioVision;
            Gizmos.DrawLine(anterior, p);
            anterior = p;
        }

        // Radios de oído
        Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, radioOidoCaminando);
        Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, radioOidoCorriendo);
    }
}
