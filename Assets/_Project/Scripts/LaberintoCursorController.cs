using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class LaberintoCursorController : MonoBehaviour
{
    [Header("Estado del Jugador")]
    public PlayerState state = new PlayerState();

    [Header("Parámetros de Movimiento")]
    public float baseSpeed = 4.5f;
    [Range(0.1f, 1f)]
    public float crystalFrictionMultiplier = 0.45f;
    public float normalResponsiveness = 25f;
    public float injuredResponsiveness = 5f;

    [Header("Reglas y Castigo del Laberinto")]
    public float levelTimeLimit = 25f;
    public float impactDamage = 12f;           // Golpe seco al tocar la pared
    public float damagePerSecond = 15f;        // Daño continuo por segundo pegado

    [Header("Estado en Vivo")]
    public float remainingTime;
    public bool isTouchingCrystal = false;
    public bool hasReachedGoal = false;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Vector2 moveInput;
    private Color originalColor;
    private bool isTransitioning = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
            originalColor = spriteRenderer.color;
    }

    void Start()
    {
        remainingTime = levelTimeLimit;
    }

    void Update()
    {
        if (state.isEliminated || hasReachedGoal)
        {
            moveInput = Vector2.zero;
            return;
        }

        // Cuenta regresiva
        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            state.TakeDamage(state.currentHP);
            if (spriteRenderer != null) spriteRenderer.color = Color.black;
            Debug.Log("<color=red>¡TIEMPO AGOTADO EN EL LABERINTO!</color>");
            ProgramarTransicion(nameof(VolverAlMenuPorDerrota), 2f);
            return;
        }

        // Lectura de teclado
        Vector2 input = Vector2.zero;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) input.y += 1;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) input.y -= 1;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) input.x -= 1;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) input.x += 1;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Tecla 1: Activa/Desactiva Necrosis
            if (Keyboard.current.digit1Key.wasPressedThisFrame)
            {
                state.hasLegNecrosis = !state.hasLegNecrosis;
                Debug.Log($"[DEBUG] Necrosis Activa: {state.hasLegNecrosis}");
            }
            // Tecla 2: Reiniciar escena
            if (Keyboard.current.digit2Key.wasPressedThisFrame)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
#endif
        }

        moveInput = input.normalized;

        // Daño continuo mientras sigue pegado al cristal
        if (isTouchingCrystal)
        {
            ApplyCrystalDamage(damagePerSecond * Time.deltaTime);
        }
    }

    void FixedUpdate()
    {
        if (state.isEliminated || hasReachedGoal)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        float currentSpeed = baseSpeed;
        float responsiveness = normalResponsiveness;

        if (state.hasLegNecrosis)
        {
            currentSpeed *= 0.75f;
            responsiveness = injuredResponsiveness;
        }

        if (isTouchingCrystal)
            currentSpeed *= crystalFrictionMultiplier;

        Vector2 targetVelocity = moveInput * currentSpeed;
        rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, targetVelocity, responsiveness * Time.fixedDeltaTime);
    }

    private void ApplyCrystalDamage(float amount)
    {
        state.TakeDamage(amount);
        if (state.isEliminated)
        {
            Debug.Log("<color=red>¡ELIMINADO POR LOS CRISTALES!</color>");
            if (spriteRenderer != null) spriteRenderer.color = Color.black;
            ProgramarTransicion(nameof(VolverAlMenuPorDerrota), 2f);
        }
    }

    // Castigo instantáneo apenas choca con un muro
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("CristalPeligro") && !state.isEliminated && !hasReachedGoal)
        {
            isTouchingCrystal = true;
            if (spriteRenderer != null) spriteRenderer.color = Color.red;
            ApplyCrystalDamage(impactDamage);
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("CristalPeligro") && !state.isEliminated && !hasReachedGoal)
        {
            isTouchingCrystal = true;
            if (spriteRenderer != null) spriteRenderer.color = Color.red;
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("CristalPeligro"))
        {
            isTouchingCrystal = false;
            if (spriteRenderer != null && !state.isEliminated)
                spriteRenderer.color = originalColor;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("MetaLaberinto") && !state.isEliminated && !hasReachedGoal)
        {
            hasReachedGoal = true;
            rb.linearVelocity = Vector2.zero;
            if (spriteRenderer != null) spriteRenderer.color = Color.green;
            Debug.Log($"<color=green>¡META ALCANZADA! Tiempo: {remainingTime:F1}s | HP: {state.currentHP:F1}</color>");
            ProgramarTransicion(nameof(AvanzarARuleta), 1.5f);
        }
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