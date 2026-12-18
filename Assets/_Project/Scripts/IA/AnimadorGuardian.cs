using UnityEngine;

/// <summary>
/// Conecta la IA del Guardián con el Animator de su modelo:
///   • Velocidad real del CharacterController → quieto / caminar / correr (blend tree).
///   • <see cref="EnemigoGuardianIA.OnGolpeIniciado"/> → animación de ataque, acelerada para que
///     el brazo conecte justo cuando la IA aplica el daño.
/// La IA no sabe que existe un modelo: si se quita este componente, sigue funcionando igual.
/// </summary>
[RequireComponent(typeof(EnemigoGuardianIA))]
public class AnimadorGuardian : MonoBehaviour
{
    [Tooltip("Animator del modelo (hijo del Guardián).")]
    public Animator animator;
    [Tooltip("Segundo del clip de ataque en el que el brazo golpea, a velocidad normal.")]
    public float segundoImpacto = 0.78f;
    [Tooltip("Suavizado al cambiar entre quieto, caminar y correr.")]
    public float suavizado = 0.12f;

    private static readonly int Velocidad = Animator.StringToHash("Velocidad");
    private static readonly int Atacando = Animator.StringToHash("Atacando");
    private static readonly int Atacar = Animator.StringToHash("Atacar");
    private static readonly int RitmoAtaque = Animator.StringToHash("RitmoAtaque");

    private EnemigoGuardianIA ia;

    private void Awake()
    {
        ia = GetComponent<EnemigoGuardianIA>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null)
        {
            Debug.LogWarning("[4Die IA] El Guardián no tiene un modelo con Animator.");
            enabled = false;
            return;
        }
        animator.applyRootMotion = false; // Quien mueve al Guardián es la IA, no la animación
        animator.fireEvents = false;      // Los clips de Starter Assets traen eventos de pasos (OnFootstep) que aquí nadie usa
    }

    private void OnEnable()
    {
        if (ia != null) ia.OnGolpeIniciado += AlIniciarGolpe;
    }

    private void OnDisable()
    {
        if (ia != null) ia.OnGolpeIniciado -= AlIniciarGolpe;
    }

    private void Update()
        => MostrarMovimiento(ia.VelocidadActual, ia.EstadoActual == EnemigoGuardianIA.TipoEstado.Atacar);

    internal void MostrarMovimiento(float velocidad, bool atacando)
    {
        if (animator == null || Time.deltaTime <= 0f) return;
        animator.SetFloat(Velocidad, velocidad, suavizado, Time.deltaTime);
        animator.SetBool(Atacando, atacando);
    }

    private void AlIniciarGolpe() => MostrarGolpe(ia.preparacionAtaque);

    internal void MostrarGolpe(float preparacion)
    {
        if (animator == null) return;
        animator.SetFloat(RitmoAtaque, segundoImpacto / Mathf.Max(0.05f, preparacion));
        animator.SetBool(Atacando, true);
        animator.SetTrigger(Atacar);
    }
}
