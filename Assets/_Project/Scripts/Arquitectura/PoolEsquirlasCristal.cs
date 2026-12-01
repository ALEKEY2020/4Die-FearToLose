using UnityEngine;
using UnityEngine.Pool;

/// <summary>
/// Object Pooling de los efectos de cristal roto.
///
/// Cada golpe contra una pared de cristal necesita un sistema de partículas. En vez de crear
/// y destruir uno por golpe (Instantiate/Destroy generan basura y tirones del GC), se reutilizan
/// desde un <see cref="ObjectPool{T}"/>:
///   Get()     → saca un efecto inactivo (o crea uno si no hay) y lo reproduce en el punto del impacto.
///   Release() → cuando el sistema termina (OnParticleSystemStopped) vuelve desactivado al pool.
///
/// Se crea solo al arrancar el juego y escucha <see cref="GameEvents.OnImpactoCristal"/>:
/// el jugador no sabe que este sistema existe (arquitectura desacoplada por eventos).
/// </summary>
public class PoolEsquirlasCristal : MonoBehaviour
{
    public static PoolEsquirlasCristal Instancia { get; private set; }

    [Header("Pool")]
    public int capacidadInicial = 8;
    public int capacidadMaxima = 24;

    [Header("Efecto")]
    public int esquirlasPorImpacto = 18;
    public Vector2 tamanoEsquirla = new Vector2(0.04f, 0.12f);
    public Vector2 velocidadEsquirla = new Vector2(2f, 5f);
    public float duracion = 1.1f;

    // Para la defensa / depuración: cuántos efectos se crearon de verdad en toda la partida
    public int CreadosTotales { get; private set; }
    public int Activos => pool != null ? pool.CountActive : 0;
    public int Inactivos => pool != null ? pool.CountInactive : 0;

    private ObjectPool<EfectoEsquirlas> pool;
    private Mesh mallaCubo;
    private Material materialRespaldo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CrearAlIniciar()
    {
        if (Instancia != null) return;
        GameObject go = new GameObject("[PoolEsquirlasCristal]");
        DontDestroyOnLoad(go);
        go.AddComponent<PoolEsquirlasCristal>();
    }

    private void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Destroy(gameObject);
            return;
        }
        Instancia = this;

        mallaCubo = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) materialRespaldo = new Material(shader) { color = new Color(0.7f, 0.9f, 1f, 0.8f) };

        pool = new ObjectPool<EfectoEsquirlas>(
            createFunc: CrearEfecto,
            actionOnGet: e => e.gameObject.SetActive(true),
            actionOnRelease: e => e.gameObject.SetActive(false),
            // Unity vacía los pools al salir del Play, cuando los efectos ya se destruyeron con la escena:
            // por eso se comprueba que el objeto siga existiendo antes de destruirlo.
            actionOnDestroy: e => { if (e != null) Destroy(e.gameObject); },
            collectionCheck: true,          // Avisa en el Editor si se devuelve dos veces el mismo objeto
            defaultCapacity: capacidadInicial,
            maxSize: capacidadMaxima);

        // Precalentar: crear algunos efectos al inicio para no hacerlo en pleno juego
        EfectoEsquirlas[] precalentados = new EfectoEsquirlas[capacidadInicial];
        for (int i = 0; i < capacidadInicial; i++) precalentados[i] = pool.Get();
        foreach (EfectoEsquirlas e in precalentados) pool.Release(e);
    }

    private void OnEnable() => GameEvents.OnImpactoCristal += AlImpactarCristal;
    private void OnDisable() => GameEvents.OnImpactoCristal -= AlImpactarCristal;

    private void AlImpactarCristal(Vector3 punto, Vector3 normal, Material material)
    {
        EfectoEsquirlas efecto = pool.Get();
        efecto.Reproducir(punto, normal, material != null ? material : materialRespaldo);
    }

    /// <summary>Lo llama cada efecto al terminar sus partículas.</summary>
    public void Devolver(EfectoEsquirlas efecto) => pool.Release(efecto);

    private EfectoEsquirlas CrearEfecto()
    {
        CreadosTotales++;

        GameObject go = new GameObject($"Esquirlas_{CreadosTotales}");
        go.transform.SetParent(transform, false);
        go.SetActive(false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = duracion;
        main.startLifetime = new ParticleSystem.MinMaxCurve(duracion * 0.5f, duracion);
        main.startSpeed = new ParticleSystem.MinMaxCurve(velocidadEsquirla.x, velocidadEsquirla.y);
        main.startSize = new ParticleSystem.MinMaxCurve(tamanoEsquirla.x, tamanoEsquirla.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = esquirlasPorImpacto * 2;
        main.stopAction = ParticleSystemStopAction.Callback; // → OnParticleSystemStopped

        ParticleSystem.EmissionModule emision = ps.emission;
        emision.rateOverTime = 0f;
        emision.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)esquirlasPorImpacto) });

        ParticleSystem.ShapeModule forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Hemisphere;
        forma.radius = 0.15f;

        ParticleSystem.RotationOverLifetimeModule giro = ps.rotationOverLifetime;
        giro.enabled = true;
        giro.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

        ParticleSystem.SizeOverLifetimeModule tamano = ps.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
        if (mallaCubo != null)
        {
            rend.renderMode = ParticleSystemRenderMode.Mesh;
            rend.mesh = mallaCubo;
        }
        rend.sharedMaterial = materialRespaldo;

        EfectoEsquirlas efecto = go.AddComponent<EfectoEsquirlas>();
        efecto.Inicializar(this, ps, rend);
        return efecto;
    }
}
