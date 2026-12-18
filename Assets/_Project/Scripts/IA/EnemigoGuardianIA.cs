using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián del laberinto. Cada frame ejecuta el ciclo SENSAR → PENSAR → ACTUAR:
///   • Sensar: <see cref="PercepcionEnemigo"/> actualiza visión y oído.
///   • Pensar: <see cref="Pensar"/> aplica la tabla de transiciones de la FSM.
///   • Actuar: el estado activo mueve al enemigo (camino A* de <see cref="GridNavegacion"/>) o ataca.
///
/// Transiciones:
///   Patrullar  --oye ruido-->            Investigar
///   Patrullar/Investigar --ve jugador--> Perseguir
///   Perseguir  --en rango de ataque-->   Atacar
///   Atacar     --sale del rango-->       Perseguir
///   Perseguir/Atacar --lo pierde de vista--> Investigar (última posición vista)
///   Investigar --busca sin éxito-->      Patrullar
///   Cualquiera --jugador eliminado o a salvo--> Patrullar
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PercepcionEnemigo))]
public class EnemigoGuardianIA : MonoBehaviour
{
    public enum TipoEstado { Patrullar, Investigar, Perseguir, Atacar }
    internal interface IContextoGuardian
    {
        bool Simulando { get; }
        bool Sensar(PercepcionEnemigo sensor);
        void AplicarGolpe(Transform objetivo, float danio, float alcance);
        void RutaInaccesible(Transform objetivo);
        bool IgnorarEnVision(Collider collider);
    }

    [Header("Movimiento")]
    public float velocidadPatrulla = 1.8f;
    public float velocidadInvestigar = 2.6f;
    public float velocidadPersecucion = 3.6f;   // Algo menos que el sprint del jugador (≈5.3) para que se pueda escapar
    public float velocidadGiro = 540f;
    public float gravedad = -15f;
    public float intervaloReplanificar = 0.35f;  // Cada cuánto se recalcula A* si el destino se mueve

    [Header("Patrulla")]
    [Tooltip("Puntos de patrulla. Si queda vacío se generan automáticamente alrededor de la posición inicial.")]
    public Transform[] puntosPatrulla;
    public int puntosAutomaticos = 4;
    public float radioPatrullaAutomatica = 14f;
    public float esperaEnPunto = 1.5f;

    [Header("Investigación")]
    public float tiempoBusqueda = 3f;

    [Header("Ataque")]
    public float rangoAtaque = 1.6f;
    public float danioAtaque = 15f;
    public float cadenciaAtaque = 1.2f;
    [Tooltip("Segundos desde que empieza el golpe hasta que hace daño. La animación se ajusta a este tiempo.")]
    public float preparacionAtaque = 0.5f;

    [Header("Feedback visual (opcional)")]
    public Light luzOjos;
    public Color colorPatrulla = new Color(1f, 0.85f, 0.3f);
    public Color colorInvestigar = new Color(1f, 0.5f, 0.1f);
    public Color colorPersecucion = Color.red;

    // ---- Estado público de solo lectura (lo usan los estados y la depuración)
    public TipoEstado EstadoActual => estadoActual != null ? estadoActual.Tipo : TipoEstado.Patrullar;
    public PercepcionEnemigo Percepcion { get; private set; }
    public Vector3 PuntoInvestigacion { get; private set; }
    public List<Vector3> RutaPatrulla { get; } = new List<Vector3>();

    /// <summary>Velocidad horizontal real (m/s). La usa <see cref="AnimadorGuardian"/> para elegir la animación.</summary>
    public float VelocidadActual
    {
        get
        {
            Vector3 v = controlador.velocity;
            v.y = 0f;
            return v.magnitude;
        }
    }

    /// <summary>Se dispara al empezar cada golpe, <see cref="preparacionAtaque"/> segundos antes del daño.</summary>
    public event Action OnGolpeIniciado;

    private CharacterController controlador;
    private GridNavegacion grid;
    private Laberinto3DController jugador;
    private IContextoGuardian contexto;
    private float tiempoBloqueado;
    private float tiempoSinProgreso;
    private bool rutaInterrumpida;

    private Dictionary<TipoEstado, EstadoEnemigo> estados;
    private EstadoEnemigo estadoActual;
    private EstadoInvestigar estadoInvestigar;

    private List<Vector3> camino;
    private int indiceCamino;
    private Vector3 destinoPlanificado;
    private float tiempoReplanificar;
    private Vector3 movimientoFrame;
    private float velocidadVertical;

    private void Awake()
    {
        controlador = GetComponent<CharacterController>();
        Percepcion = GetComponent<PercepcionEnemigo>();

        estadoInvestigar = new EstadoInvestigar(this);
        estados = new Dictionary<TipoEstado, EstadoEnemigo>
        {
            { TipoEstado.Patrullar, new EstadoPatrullar(this) },
            { TipoEstado.Investigar, estadoInvestigar },
            { TipoEstado.Perseguir, new EstadoPerseguir(this) },
            { TipoEstado.Atacar, new EstadoAtacar(this) },
        };
    }

    private void Start()
    {
        if (contexto == null)
            grid = GridNavegacion.Instancia != null ? GridNavegacion.Instancia : FindAnyObjectByType<GridNavegacion>();
        if (grid == null)
        {
            Debug.LogWarning("[4Die IA] No hay GridNavegacion en la escena; se crea una automáticamente.");
            grid = new GameObject("NavegacionIA").AddComponent<GridNavegacion>();
            grid.Construir();
        }
        else if (!grid.Lista)
        {
            grid.Construir();
        }

        if (contexto == null)
        {
            jugador = FindAnyObjectByType<Laberinto3DController>();
            Percepcion.Configurar(jugador != null ? jugador.transform : null);
            if (jugador == null) Debug.LogWarning("[4Die IA] El Guardián no encontró al jugador (Laberinto3DController).");
        }

        PrepararRutaPatrulla();
        CambiarEstado(TipoEstado.Patrullar);
    }

    internal void ConfigurarCooperativo(GridNavegacion navegacion, IContextoGuardian autoridad)
    {
        grid = navegacion;
        contexto = autoridad;
        Percepcion.IgnorarEnVision = autoridad.IgnorarEnVision;
    }

    private void Update()
    {
        if (contexto != null && !contexto.Simulando) return;
        movimientoFrame = Vector3.zero;

        bool jugadorActivo;
        if (contexto == null)
        {
            Percepcion.Sensar();
            jugadorActivo = jugador != null && jugador.EstaActivo;
        }
        else
        {
            Transform anterior = Percepcion.Jugador;
            jugadorActivo = contexto.Sensar(Percepcion);
            if (!ReferenceEquals(anterior, Percepcion.Jugador))
            {
                camino = null;
                rutaInterrumpida = false;
                tiempoBloqueado = 0f;
                tiempoSinProgreso = 0f;
                // Reinicia la preparación al cambiar de objetivo. Un golpe pendiente no cambia de receptor.
                if (Percepcion.Jugador == null) CambiarEstado(TipoEstado.Patrullar);
                else if (EstadoActual == TipoEstado.Atacar) CambiarEstado(TipoEstado.Perseguir);
            }
        }
        Pensar(jugadorActivo);   // PENSAR
        estadoActual.Actualizar(); // ACTUAR

        AplicarMovimiento();
    }

    // ------------------------------------------------------------------ PENSAR (tabla de transiciones)

    private void Pensar(bool jugadorActivo)
    {
        if (!jugadorActivo)
        {
            if (EstadoActual != TipoEstado.Patrullar) CambiarEstado(TipoEstado.Patrullar);
            return;
        }

        if (Percepcion.VeJugador)
        {
            float distancia = Percepcion.DistanciaJugador;
            // Histéresis: una vez atacando, se tolera un poco más de distancia para no parpadear entre estados.
            bool enRango = distancia <= rangoAtaque || (EstadoActual == TipoEstado.Atacar && distancia <= rangoAtaque * 1.25f);
            CambiarEstado(enRango ? TipoEstado.Atacar : TipoEstado.Perseguir);
            return;
        }

        // No lo ve
        if (EstadoActual == TipoEstado.Perseguir || EstadoActual == TipoEstado.Atacar)
        {
            Investigar(Percepcion.UltimaPosicionVista);
            return;
        }

        if (Percepcion.OyoRuido)
        {
            Investigar(Percepcion.UltimoRuido);
            return;
        }

        if (EstadoActual == TipoEstado.Investigar && estadoInvestigar.Terminado)
            CambiarEstado(TipoEstado.Patrullar);
    }

    private void Investigar(Vector3 punto)
    {
        PuntoInvestigacion = punto;
        if (EstadoActual == TipoEstado.Investigar) estadoInvestigar.ReiniciarBusqueda();
        else CambiarEstado(TipoEstado.Investigar);
    }

    private void CambiarEstado(TipoEstado nuevo)
    {
        if (estadoActual != null && estadoActual.Tipo == nuevo) return;

        estadoActual?.Salir();
        estadoActual = estados[nuevo];
        tiempoBloqueado = tiempoSinProgreso = 0f;
        rutaInterrumpida = false;
        camino = null; // Cada estado planifica su propio camino
        estadoActual.Entrar();

        ActualizarLuz(nuevo);
        Debug.Log($"[4Die IA] {name} → {nuevo}");
        GameEvents.NotificarEstadoEnemigo(name, nuevo.ToString());
    }

    internal void ActualizarLuz(TipoEstado estado)
    {
        if (luzOjos == null) return;
        switch (estado)
        {
            case TipoEstado.Patrullar: luzOjos.color = colorPatrulla; break;
            case TipoEstado.Investigar: luzOjos.color = colorInvestigar; break;
            default: luzOjos.color = colorPersecucion; break;
        }
    }

    // ------------------------------------------------------------------ ACTUAR (acciones que usan los estados)

    /// <summary>Avanza por el camino A* hacia el destino. Devuelve true al llegar (o si no hay camino).</summary>
    public bool SeguirCamino(Vector3 destino, float velocidad)
    {
        if (rutaInterrumpida)
        {
            rutaInterrumpida = false;
            camino = null;
            return true;
        }
        tiempoReplanificar -= Time.deltaTime;
        bool destinoCambio = (destino - destinoPlanificado).sqrMagnitude > 0.5f;
        bool caminoTerminado = camino != null && indiceCamino >= camino.Count;
        // Si el destino se mueve (persecución) se replanifica como mucho cada 'intervaloReplanificar';
        // si el camino anterior ya terminó, se planifica el nuevo destino al momento.
        if (camino == null || (destinoCambio && (tiempoReplanificar <= 0f || caminoTerminado)))
        {
            camino = grid.BuscarCamino(transform.position, destino);
            destinoPlanificado = destino;
            indiceCamino = 0;
            tiempoReplanificar = intervaloReplanificar;
            if (camino == null)
            {
                if (contexto != null && EstadoActual == TipoEstado.Perseguir)
                    contexto.RutaInaccesible(Percepcion.Jugador);
                return true;
            }
        }

        if (camino == null) return true;

        while (indiceCamino < camino.Count)
        {
            Vector3 objetivo = camino[indiceCamino];
            Vector3 delta = objetivo - transform.position;
            delta.y = 0f;
            bool esUltimo = indiceCamino == camino.Count - 1;
            if (delta.magnitude > (esUltimo ? 0.4f : 0.25f))
            {
                Vector3 direccion = delta.normalized;
                movimientoFrame = direccion * velocidad;
                MirarHacia(transform.position + direccion);
                return false;
            }
            indiceCamino++;
        }
        if (contexto != null && EstadoActual == TipoEstado.Perseguir)
            contexto.RutaInaccesible(Percepcion.Jugador);
        return true;
    }

    public void Detener() => movimientoFrame = Vector3.zero;

    public void MirarHacia(Vector3 punto)
    {
        Vector3 d = punto - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) return;
        Quaternion objetivo = Quaternion.LookRotation(d);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, objetivo, velocidadGiro * Time.deltaTime);
    }

    public void Girar(float grados) => transform.Rotate(0f, grados, 0f);

    public void IniciarGolpe() => OnGolpeIniciado?.Invoke();

    public void GolpearJugador()
    {
        if (contexto != null)
        {
            if (contexto.Simulando && Percepcion.VeJugador)
                contexto.AplicarGolpe(Percepcion.Jugador, danioAtaque, rangoAtaque * 1.3f);
            return;
        }
        if (jugador == null || !jugador.EstaActivo) return;
        if (Percepcion.DistanciaJugador > rangoAtaque * 1.3f) return;
        jugador.RecibirDanio(danioAtaque, "EL GUARDIÁN");
    }

    private void AplicarMovimiento()
    {
        if (controlador.isGrounded && velocidadVertical < 0f) velocidadVertical = -2f;
        velocidadVertical += gravedad * Time.deltaTime;

        Vector3 total = movimientoFrame;
        total.y = velocidadVertical;
        Vector3 antes = transform.position;
        var contacto = controlador.Move(total * Time.deltaTime);
        if (contexto == null) return;
        // Si un obstáculo vivo obstruye la ruta, volver a planificar desde la posición real.
        float avance = Vector3.Dot(transform.position - antes, movimientoFrame.normalized);
        bool bloqueado = (contacto & CollisionFlags.Sides) != 0 && movimientoFrame.sqrMagnitude > 0f
            && avance < movimientoFrame.magnitude * Time.deltaTime * 0.1f;
        tiempoBloqueado = bloqueado ? tiempoBloqueado + Time.deltaTime : 0f;
        tiempoSinProgreso = bloqueado ? tiempoSinProgreso + Time.deltaTime : 0f;
        if (tiempoBloqueado >= intervaloReplanificar)
        {
            camino = null;
            tiempoBloqueado = 0f;
        }
        if (tiempoSinProgreso >= intervaloReplanificar * 3f)
        {
            if (EstadoActual == TipoEstado.Perseguir) contexto.RutaInaccesible(Percepcion.Jugador);
            else rutaInterrumpida = true;
            tiempoSinProgreso = 0f;
        }
    }

    // ------------------------------------------------------------------ Patrulla

    private void PrepararRutaPatrulla()
    {
        RutaPatrulla.Clear();

        if (puntosPatrulla != null)
        {
            foreach (Transform t in puntosPatrulla)
                if (t != null) RutaPatrulla.Add(t.position);
        }
        if (RutaPatrulla.Count > 0) return;

        // Generación automática: puntos caminables, alcanzables y separados entre sí.
        Vector3 inicio = transform.position;
        RutaPatrulla.Add(inicio);
        for (int intento = 0; intento < 60 && RutaPatrulla.Count < puntosAutomaticos; intento++)
        {
            if (!grid.PuntoCaminableAleatorio(inicio, radioPatrullaAutomatica, out Vector3 p)) continue;

            bool separado = true;
            foreach (Vector3 q in RutaPatrulla)
                if ((q - p).sqrMagnitude < 16f) { separado = false; break; }
            if (!separado) continue;

            if (grid.BuscarCamino(RutaPatrulla[RutaPatrulla.Count - 1], p) != null)
                RutaPatrulla.Add(p);
        }
    }

    public int IndicePuntoPatrullaMasCercano()
    {
        int mejor = 0;
        float mejorDist = float.MaxValue;
        for (int i = 0; i < RutaPatrulla.Count; i++)
        {
            float d = (RutaPatrulla[i] - transform.position).sqrMagnitude;
            if (d < mejorDist) { mejorDist = d; mejor = i; }
        }
        return mejor;
    }

    // ------------------------------------------------------------------ Gizmos

    private void OnDrawGizmos()
    {
        // Camino actual
        if (camino != null)
        {
            Gizmos.color = Color.magenta;
            Vector3 anterior = transform.position;
            for (int i = indiceCamino; i < camino.Count; i++)
            {
                Gizmos.DrawLine(anterior + Vector3.up * 0.1f, camino[i] + Vector3.up * 0.1f);
                anterior = camino[i];
            }
        }

        // Ruta de patrulla
        Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.8f);
        foreach (Vector3 p in RutaPatrulla) Gizmos.DrawWireSphere(p + Vector3.up * 0.2f, 0.3f);

#if UNITY_EDITOR
        if (Application.isPlaying)
            UnityEditor.Handles.Label(transform.position + Vector3.up * 2.4f, EstadoActual.ToString());
#endif
    }
}
