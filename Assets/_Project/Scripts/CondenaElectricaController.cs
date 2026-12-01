using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class CondenaElectricaController : MonoBehaviour
{
    [Header("Estado del Jugador")]
    public PlayerState state = new PlayerState();

    [Header("Referencias de la Cabina")]
    public Transform waterTransform;          // NivelAgua dentro de Cabina
    public Renderer playerSprite;             // Cápsula o Sprite del jugador
    public float waterMinScaleY = 0.25f;
    public float waterMaxScaleY = 6.2f;
    public float waterBasePosY = -3.6f;

    [Header("Referencias UI del QTE y Mutilaciones")]
    public GameObject qtePanel;
    public TextMeshProUGUI keyPromptText;     // TxtTeclaQTE
    public Slider qteTimerSlider;             // BarraTiempoQTE
    public GameObject tunnelVisionOverlay;    // El objeto padre VisionTunelOverlay del Canvas

    [Header("Reglas de Condena Eléctrica")]
    public float qteWindowSeconds = 2.2f;
    public int targetQTEsToSurvive = 12;
    public int normalMaxErrors = 5;           // 5 errores permitidos sano
    public int injuredMaxErrors = 3;          // 3 errores permitidos con Mutilación de Mano

    [Header("Estado en Vivo")]
    public int currentErrors = 0;
    public int maxAllowedErrors = 5;
    [Range(0f, 10f)]
    public float waterLevel = 0f;             // 0 a 10 (10 = electrocución)
    public int completedQTEs = 0;
    public bool hasSurvived = false;

    private readonly Key[] possibleKeys = { Key.Q, Key.W, Key.E, Key.R, Key.A, Key.S, Key.D, Key.F };
    private Key currentTargetKey;
    private float currentQteTimer;
    private float startingHP = -1f;
    private bool isTransitioning = false;

    void Start()
    {
        startingHP = state.currentHP;

        if (qteTimerSlider != null)
        {
            qteTimerSlider.minValue = 0f;
            qteTimerSlider.maxValue = qteWindowSeconds;
        }

        if (tunnelVisionOverlay != null)
            tunnelVisionOverlay.SetActive(state.hasTunnelVision);

        UpdateMutilationRules();
        UpdateWaterVisuals();
        GenerateNextQTE();
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        // Con el tiempo detenido (pausa o presentación de la prueba) no se leen teclas
        if (Time.timeScale == 0f) return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Tecla 1: Mutilación de Mano (baja errores permitidos de 5 a 3)
        if (Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            state.hasHandInjury = !state.hasHandInjury;
            UpdateMutilationRules();
            RecalculateWaterAndHealth();
            Debug.Log($"[DEBUG] Mutilación de Mano: {state.hasHandInjury} | Errores: {currentErrors}/{maxAllowedErrors}");
        }

        // Tecla 2: Trauma Ocular / Visión de Túnel (oscurece el 40% exterior)
        if (Keyboard.current.digit2Key.wasPressedThisFrame)
        {
            state.hasTunnelVision = !state.hasTunnelVision;
            if (tunnelVisionOverlay != null)
                tunnelVisionOverlay.SetActive(state.hasTunnelVision);
            Debug.Log($"[DEBUG] Visión de Túnel: {state.hasTunnelVision}");
        }

        // Tecla 0: Reiniciar escena
        if (Keyboard.current.digit0Key.wasPressedThisFrame)
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
#endif

        if (state.isEliminated || hasSurvived) return;

        currentQteTimer -= Time.deltaTime;
        if (qteTimerSlider != null)
            qteTimerSlider.value = currentQteTimer;

        if (currentQteTimer <= 0f)
        {
            RegisterQTEFailure("¡TIEMPO AGOTADO!");
            return;
        }

        if (Keyboard.current[currentTargetKey].wasPressedThisFrame)
        {
            RegisterQTESuccess();
        }
        else if (Keyboard.current.anyKey.wasPressedThisFrame)
        {
            // Esc abre la pausa: no cuenta como tecla incorrecta
            if (!Keyboard.current.escapeKey.wasPressedThisFrame &&
                !Keyboard.current.digit1Key.wasPressedThisFrame &&
                !Keyboard.current.digit2Key.wasPressedThisFrame &&
                !Keyboard.current.digit0Key.wasPressedThisFrame)
            {
                RegisterQTEFailure("¡TECLA INCORRECTA!");
            }
        }
    }

    private void UpdateMutilationRules()
    {
        maxAllowedErrors = state.hasHandInjury ? injuredMaxErrors : normalMaxErrors;
    }

    private void GenerateNextQTE()
    {
        currentTargetKey = possibleKeys[Random.Range(0, possibleKeys.Length)];
        currentQteTimer = qteWindowSeconds;

        if (keyPromptText != null)
        {
            keyPromptText.text = currentTargetKey.ToString();
            keyPromptText.color = Color.white;
        }
    }

    private void RegisterQTESuccess()
    {
        completedQTEs++;
        if (completedQTEs >= targetQTEsToSurvive)
        {
            hasSurvived = true;
            if (keyPromptText != null)
            {
                keyPromptText.text = "LIBRE";
                keyPromptText.color = Color.green;
            }
            SetPlayerColor(Color.green);
            Debug.Log("<color=green>¡SOBREVIVISTE A LA CONDENA ELÉCTRICA!</color>");

            if (GameSessionManager.Instance != null)
                GameSessionManager.Instance.RegistrarVictoriaYGuardar();
            GameEvents.NotificarPruebaSuperada("CONDENA ELÉCTRICA");

            ProgramarRegresoMenu(2.5f);
            return;
        }

        GenerateNextQTE();
    }

    private void RegisterQTEFailure(string reason)
    {
        currentErrors++;
        float vidaAntes = state.currentHP;
        RecalculateWaterAndHealth();
        GameEvents.NotificarJugadorDaniado(vidaAntes - state.currentHP, state.currentHP, "LA CONDENA ELÉCTRICA");

        Debug.Log($"<color=orange>{reason} Fallos: {currentErrors}/{maxAllowedErrors} (Agua: {waterLevel * 10f:F0}%)</color>");

        if (currentErrors >= maxAllowedErrors)
        {
            state.TakeDamage(state.currentHP);
            if (keyPromptText != null)
            {
                keyPromptText.text = "KO";
                keyPromptText.color = Color.red;
            }
            SetPlayerColor(Color.yellow);
            Debug.Log("<color=red>¡ELECTROCUTADO! Límite de errores alcanzado.</color>");
            GameEvents.NotificarJugadorEliminado("LA CONDENA ELÉCTRICA");
            ProgramarRegresoMenu(2.5f);
            return;
        }

        GenerateNextQTE();
    }

    private void RecalculateWaterAndHealth()
    {
        if (startingHP < 0f) startingHP = state.currentHP;

        float errorRatio = Mathf.Clamp01((float)currentErrors / maxAllowedErrors);
        waterLevel = errorRatio * 10f;
        state.currentHP = Mathf.Max(0f, (1f - errorRatio) * startingHP);

        if (currentErrors >= maxAllowedErrors && !state.isEliminated)
        {
            state.TakeDamage(state.currentHP);
            SetPlayerColor(Color.yellow);
        }

        UpdateWaterVisuals();
    }

    private void SetPlayerColor(Color c)
    {
        if (playerSprite == null) return;
        if (playerSprite is SpriteRenderer sr) sr.color = c;
        else playerSprite.material.color = c;
    }

    private void UpdateWaterVisuals()
    {
        if (waterTransform == null) return;

        float t = waterLevel / 10f;
        float newScaleY = Mathf.Lerp(waterMinScaleY, waterMaxScaleY, t);

        Vector3 scale = waterTransform.localScale;
        scale.y = newScaleY;
        waterTransform.localScale = scale;

        Vector3 pos = waterTransform.localPosition;
        pos.y = waterBasePosY + (newScaleY - waterMinScaleY) * 0.5f;
        waterTransform.localPosition = pos;
    }

    private void ProgramarRegresoMenu(float delay)
    {
        if (isTransitioning) return;
        isTransitioning = true;
        Invoke(nameof(FinalizarYVolverAlMenu), delay);
    }

    private void FinalizarYVolverAlMenu()
    {
        GameEvents.SolicitarCambioEscena("MenuScene");
    }
}