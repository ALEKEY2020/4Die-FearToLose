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

    [Header("Modelos 3D y Avatares (0=Alberto, 1=Judy, 2=Andrés)")]
    public GameObject[] modelosPersonajes = new GameObject[3];
    public Avatar[] avataresPersonajes = new Avatar[3];

    [Header("Reglas y Castigo del Laberinto")]
    public float levelTimeLimit = 25f;
    public float impactDamage = 12f;           // Golpe seco al tocar pared de cristal
    public float damagePerSecond = 15f;        // Daño continuo por segundo pegado
    [Range(0.1f, 1f)]
    public float crystalFrictionMultiplier = 0.45f;
    [Tooltip("Radio del ruido que hace el golpe contra el cristal (lo oyen los enemigos).")]
    public float radioRuidoImpacto = 9f;

    [Header("Guardado")]
    [Tooltip("Cada cuántos segundos se guarda la posición, vida y tiempo (además de al salir del juego).")]
    public float intervaloAutoguardado = 3f;

    [Header("Estado en Vivo")]
    public float remainingTime;
    public bool isTouchingCrystal = false;
    public bool hasReachedGoal = false;

    private CharacterController controller;
    private ThirdPersonController thirdPerson;
    private Animator animatorPrincipal;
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

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        thirdPerson = GetComponent<ThirdPersonController>();
        animatorPrincipal = GetComponent<Animator>();
        inputs = GetComponent<StarterAssetsInputs>();
        playerInput = GetComponent<PlayerInput>();

        // Cursor oculto y bloqueado al centro para mover la cámara (ESC lo libera, clic lo bloquea).
        if (GetComponent<ControlCursorJuego>() == null) gameObject.AddComponent<ControlCursorJuego>();

        if (thirdPerson != null)
        {
            originalMoveSpeed = thirdPerson.MoveSpeed;
            originalSprintSpeed = thirdPerson.SprintSpeed;
        }

        // Activar modelo y Avatar en Awake para que el Animator arranque ya con el rig correcto
        ActivarModeloSeleccionado();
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

    private void ActivarModeloSeleccionado()
    {
        int indice = (GameSessionManager.Instance != null)
            ? GameSessionManager.Instance.personajeSeleccionadoIndex
            : GameSessionManager.LeerPersonajeGuardado();

        indice = Mathf.Clamp(indice, 0, modelosPersonajes.Length - 1);

        // Respaldo: si el personaje elegido aún tiene su casilla vacía (None), busca el primero disponible para no quedar invisible
        if (modelosPersonajes[indice] == null)
        {
            for (int i = 0; i < modelosPersonajes.Length; i++)
            {
                if (modelosPersonajes[i] != null)
                {
                    indice = i;
                    break;
                }
            }
        }

        for (int i = 0; i < modelosPersonajes.Length; i++)
        {
            if (modelosPersonajes[i] != null)
                modelosPersonajes[i].SetActive(i == indice);
        }

        if (animatorPrincipal != null && avataresPersonajes != null && indice < avataresPersonajes.Length)
        {
            if (avataresPersonajes[indice] != null)
            {
                animatorPrincipal.avatar = avataresPersonajes[indice];
                animatorPrincipal.Rebind();
            }
        }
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

        if (animatorPrincipal != null && TieneParametro(animatorPrincipal, AnimDie))
            animatorPrincipal.SetTrigger(AnimDie);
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
        GameEvents.SolicitarCambioEscena("RuletaCastigo_Proto");
    }

    private void VolverAlMenuPorDerrota()
    {
        GameEvents.SolicitarCambioEscena("MenuScene");
    }
}