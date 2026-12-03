using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

[RequireComponent(typeof(CharacterController))]
public class Laberinto3DController : MonoBehaviour
{
    [Header("Punto de Inicio")]
    public Transform puntoSpawn;

    [Header("Estado del Jugador")]
    [System.NonSerialized]
    public PlayerState state = new PlayerState();

    [Header("Reglas y Castigo del Laberinto")]
    public float levelTimeLimit = 120f;
    public float impactDamage = 12f;           // Golpe seco al tocar pared de cristal
    public float damagePerSecond = 10f;        // Daño continuo por segundo pegado
    [Range(0.1f, 1f)]
    public float crystalFrictionMultiplier = 0.45f;
    [Tooltip("Radio del ruido que hace el golpe contra el cristal (lo oyen los enemigos).")]
    public float radioRuidoImpacto = 9f;

    [Header("Reacción al daño")]
    [Tooltip("Daño de un solo golpe a partir del cual siempre se ve la reacción (cristal, Guardián).")]
    public float danioGolpeFuerte = 5f;
    [Tooltip("Con daño continuo (zona tóxica, pegado al cristal), cada cuántos segundos se repite la reacción.")]
    public float intervaloReaccionDanio = 1.2f;

    [Header("Guardado")]
    [Tooltip("Cada cuántos segundos se guarda la posición, vida y tiempo (además de al salir del juego).")]
    public float intervaloAutoguardado = 3f;

    [Header("Estado en Vivo")]
    public float remainingTime;
    public bool isTouchingCrystal = false;
    public bool hasReachedGoal = false;

    private CharacterController controller;
    private ThirdPersonController thirdPerson;
    private float originalMoveSpeed;
    private float originalSprintSpeed;
    private float crystalCooldown = 0f;
    private bool isTransitioning = false;
    private bool muerteReproducida = false;
    private StarterAssetsInputs inputs;
    private PlayerInput playerInput;
    private float temporizadorAutoguardado;
    private bool movidoPorPlataforma;

    private static readonly int AnimDie = Animator.StringToHash("Die");
    private static readonly int AnimDanio = Animator.StringToHash("Danio");
    private const string CapaDanio = "Danio"; // Capa del Animator que solo afecta al torso
    private float proximaReaccionDanio;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        thirdPerson = GetComponent<ThirdPersonController>();
        inputs = GetComponent<StarterAssetsInputs>();
        playerInput = GetComponent<PlayerInput>();

        // Cursor oculto y bloqueado al centro para mover la cámara (ESC lo libera, clic lo bloquea).
        if (GetComponent<ControlCursorJuego>() == null) gameObject.AddComponent<ControlCursorJuego>();

        if (thirdPerson != null)
        {
            originalMoveSpeed = thirdPerson.MoveSpeed;
            originalSprintSpeed = thirdPerson.SprintSpeed;
        }
    }

    void Start()
    {
        remainingTime = levelTimeLimit;

        if (puntoSpawn != null)
            Teletransportar(puntoSpawn.position, puntoSpawn.rotation);

        // LOAD: si se pulsó "Continuar", volver a la posición y al tiempo guardados
        string escena = gameObject.scene.name;
        if (GameSessionManager.Instance != null &&
            GameSessionManager.Instance.TomarRestauracion(escena, out DatosRestauracion datos))
        {
            Teletransportar(datos.posicion, Quaternion.Euler(0f, datos.rotacionY, 0f));
            if (datos.tiempoRestante > 0f) remainingTime = datos.tiempoRestante;
            Debug.Log($"[4Die] Partida restaurada: posición {datos.posicion}, tiempo {remainingTime:F1}s, HP {state.currentHP:F0}.");
        }

        temporizadorAutoguardado = intervaloAutoguardado;
    }

    private void Teletransportar(Vector3 posicion, Quaternion rotacion)
    {
        // El CharacterController ignora los cambios de posición mientras está activo
        controller.enabled = false;
        transform.SetPositionAndRotation(posicion, rotacion);
        controller.enabled = true;
    }

    // ------------------------------------------------------------------ SAVE dentro del nivel

    private void GuardarEstado()
    {
        if (GameSessionManager.Instance == null || !EstaActivo) return;
        GameSessionManager.Instance.GuardarEstadoEnNivel(
            gameObject.scene.name, transform.position, transform.eulerAngles.y, remainingTime);
    }

    private void OnApplicationQuit()
    {
        // Al cerrar el juego (o parar el Play en el Editor) se guarda el último estado
        GuardarEstado();
    }

    private void OnDestroy()
    {
        // Al salir del nivel sin terminarlo (p. ej. "Salir al menú" desde la pausa) también se guarda.
        // Si murió o llegó a la meta, EstaActivo es false y no se guarda nada.
        GuardarEstado();
    }

    void Update()
    {
        if (state.isEliminated && !muerteReproducida)
            ReproducirMuerte();

        if (state.isEliminated || hasReachedGoal)
        {
            if (thirdPerson != null)
            {
                thirdPerson.MoveSpeed = 0f;
                thirdPerson.SprintSpeed = 0f;
            }
            return;
        }

        // Guardado periódico de posición, vida y tiempo
        temporizadorAutoguardado -= Time.deltaTime;
        if (temporizadorAutoguardado <= 0f)
        {
            temporizadorAutoguardado = intervaloAutoguardado;
            GuardarEstado();
        }

        // Cuenta regresiva del laberinto
        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            RecibirDanio(state.currentHP, "EL TIEMPO");
            return;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Teclas rápidas de prueba (1 = Necrosis, 2 = Reiniciar). Solo en Editor / Development Build.
        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame)
                state.hasLegNecrosis = !state.hasLegNecrosis;

            if (Keyboard.current.digit2Key.wasPressedThisFrame)
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
#endif

        // Penalización de velocidad por necrosis o contacto con cristal
        if (thirdPerson != null)
        {
            float factor = 1f;
            if (state.hasLegNecrosis) factor *= 0.75f;
            if (isTouchingCrystal) factor *= crystalFrictionMultiplier;

            thirdPerson.MoveSpeed = originalMoveSpeed * factor;
            thirdPerson.SprintSpeed = originalSprintSpeed * factor;
        }

        // Daño continuo mientras sigue pegado a una pared de cristal
        if (crystalCooldown > 0f)
        {
            crystalCooldown -= Time.deltaTime;
            ApplyCrystalDamage(damagePerSecond * Time.deltaTime);
        }
        else
        {
            isTouchingCrystal = false;
        }
    }

    /// <summary>
    /// Desplazamiento causado por una plataforma móvil. Si ese empujón roza una pared de cristal
    /// no se aplica daño: no es culpa del jugador.
    /// </summary>
    public void MoverConPlataforma(Vector3 delta)
    {
        movidoPorPlataforma = true;
        controller.Move(delta);
        movidoPorPlataforma = false;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // OnControllerColliderHit se ejecuta dentro de controller.Move: aquí sabemos quién causó el choque
        if (movidoPorPlataforma) return;

        if (hit.gameObject.CompareTag("CristalPeligro") && !state.isEliminated && !hasReachedGoal)
        {
            if (!isTouchingCrystal)
            {
                ApplyCrystalDamage(impactDamage);
                // El golpe contra el cristal hace ruido: los enemigos cercanos vienen a investigar.
                GameEvents.EmitirRuido(transform.position, radioRuidoImpacto);
                // Efecto visual de esquirlas (lo dibuja PoolEsquirlasCristal con Object Pooling).
                Renderer rendPared = hit.collider.GetComponent<Renderer>();
                GameEvents.NotificarImpactoCristal(hit.point, hit.normal, rendPared != null ? rendPared.sharedMaterial : null);
            }

            isTouchingCrystal = true;
            crystalCooldown = 0.15f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("MetaLaberinto") && !state.isEliminated && !hasReachedGoal)
        {
            hasReachedGoal = true;
            Debug.Log($"<color=green>¡META ALCANZADA! Tiempo: {remainingTime:F1}s | HP: {state.currentHP:F1}</color>");
            GameEvents.NotificarMetaAlcanzada(remainingTime);
            GameEvents.NotificarPruebaSuperada("LLAVE A LA LIBERTAD");
            ProgramarTransicion(nameof(AvanzarARuleta), 1.5f);
        }
    }

    /// <summary>True mientras el jugador sigue jugando (ni eliminado ni a salvo en la meta).</summary>
    public bool EstaActivo => !state.isEliminated && !hasReachedGoal;

    private void ApplyCrystalDamage(float amount)
    {
        RecibirDanio(amount, "LOS CRISTALES");
    }

    /// <summary>Cura vida sin pasar del máximo. Devuelve cuánto se curó realmente.</summary>
    public float Curar(float cantidad)
    {
        if (!EstaActivo || cantidad <= 0f) return 0f;
        float antes = state.currentHP;
        state.currentHP = Mathf.Min(state.maxHP, state.currentHP + cantidad);
        return state.currentHP - antes;
    }

    /// <summary>Punto único de entrada de daño al jugador (cristales, enemigos...).</summary>
    public void RecibirDanio(float cantidad, string fuente)
    {
        if (!EstaActivo) return;

        state.TakeDamage(cantidad);
        GameEvents.NotificarJugadorDaniado(cantidad, state.currentHP, fuente);
        if (state.isEliminated)
        {
            ReproducirMuerte();
            Debug.Log($"<color=red>¡ELIMINADO POR {fuente}!</color>");
            GameEvents.NotificarJugadorEliminado(fuente);
            ProgramarTransicion(nameof(VolverAlMenuPorDerrota), 2f);
        }
        else
        {
            ReproducirReaccionDanio(cantidad);
        }
    }

    /// <summary>Se encoge de dolor sin dejar de moverse. El daño continuo llega cada frame, así que se espacia.</summary>
    private void ReproducirReaccionDanio(float cantidad)
    {
        if (cantidad < danioGolpeFuerte && Time.time < proximaReaccionDanio) return;
        proximaReaccionDanio = Time.time + intervaloReaccionDanio;

        Animator animator = GetComponent<Animator>();
        if (animator != null && TieneParametro(animator, AnimDanio)) animator.SetTrigger(AnimDanio);
    }

    private void ReproducirMuerte()
    {
        if (muerteReproducida) return;
        muerteReproducida = true;

        // Cortar el input para que el cuerpo no gire ni salte mientras cae (la gravedad sigue activa).
        if (playerInput != null) playerInput.enabled = false;
        if (inputs != null)
        {
            inputs.move = Vector2.zero;
            inputs.look = Vector2.zero;
            inputs.jump = false;
            inputs.sprint = false;
        }

        // El Avatar lo asigna CargadorPersonaje3D; aquí solo se usa el Animator del jugador
        Animator animatorPrincipal = GetComponent<Animator>();
        if (animatorPrincipal != null && TieneParametro(animatorPrincipal, AnimDie))
        {
            // Que una reacción a medias no tape la caída
            int capa = animatorPrincipal.GetLayerIndex(CapaDanio);
            if (capa >= 0) animatorPrincipal.SetLayerWeight(capa, 0f);
            animatorPrincipal.SetTrigger(AnimDie);
        }
        else
            Debug.LogWarning("[4Die] El Animator del jugador no tiene el trigger 'Die'. Revisa 4Die > Animaciones > Revisar animacion de muerte ahora.");
    }

    private static bool TieneParametro(Animator animator, int hash)
    {
        if (animator.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.nameHash == hash) return true;
        return false;
    }

    private void ProgramarTransicion(string metodo, float delay)
    {
        if (isTransitioning) return;
        isTransitioning = true;
        Invoke(metodo, delay);
    }

    private void AvanzarARuleta()
    {
        GameEvents.SolicitarCambioEscena("RuletaCastigo_3D");
    }

    private void VolverAlMenuPorDerrota()
    {
        GameEvents.SolicitarCambioEscena("MenuScene");
    }
}