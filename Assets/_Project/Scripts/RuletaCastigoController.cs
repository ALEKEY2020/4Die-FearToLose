using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class RuletaCastigoController : MonoBehaviour
{
    [Header("Estado del Jugador")]
    public PlayerState state = new PlayerState();

    [Header("Referencias de la Ruleta")]
    public Transform wheelDisc;               // El objeto padre RuletaDisco
    public RectTransform labelsContainer;     // El CanvasEtiquetas (World Space) hijo de RuletaDisco
    public TextMeshProUGUI resultText;        // TxtResultadoRuleta (texto pequeño superior)
    public Button spinButton;                 // BtnGirar

    [Header("Panel de Veredicto Final (Grande)")]
    public GameObject verdictPanel;           // PanelVeredicto (inicia desactivado)
    public TextMeshProUGUI verdictTitleText;  // TxtTituloVeredicto
    public TextMeshProUGUI verdictDescText;   // TxtDescVeredicto

    [Header("Ajuste Visual de Etiquetas")]
    public float labelRadius = 135f;
    public float labelFontSize = 26f;

    [Header("Parámetros de Giro y Suspenso")]
    public float spinDuration = 5.5f;         // Más largo para darle tensión al frenado
    [Range(2f, 7f)]
    public float suspenseCurvePower = 5f;     // Exponente alto = los últimos segundos gira muy lento
    public int minFullSpins = 5;
    public int maxFullSpins = 8;
    public float healAmount = 50f;

    // Títulos grandes para el veredicto
    private readonly string[] verdictTitles = new string[]
    {
        "NECROSIS DE PIERNA",
        "CORTE EN MANO",
        "TRAUMA OCULAR",
        "INDULTO Y CURACIÓN"
    };

    // Descripciones detalladas de lo que es y lo que implica en los últimos 3 niveles
    private readonly string[] verdictDescriptions = new string[]
    {
        "Daño muscular severo en tus extremidades inferiores.\n\nIMPLICACIÓN: Tu velocidad de desplazamiento se reduce un 25% y tu respuesta al girar será más torpe en las pruebas restantes.",
        "Laceración profunda en tu mano dominante.\n\nIMPLICACIÓN: Pierdes precisión y reflejos. En la Condena Eléctrica tu margen máximo de fallos baja de 5 a solo 3 errores.",
        "Hemorragia interna en el nervio óptico.\n\nIMPLICACIÓN: Sufres visión de túnel permanente. El 40% exterior de tu pantalla quedará oscurecido durante los últimos 3 niveles.",
        "Suerte absoluta en la sala de castigo.\n\nIMPLICACIÓN: Recibes atención médica de emergencia. Recuperas hasta +50 HP y se elimina una secuela activa si tenías alguna."
    };

    // Etiquetas cortas sobre el disco
    private readonly string[] wheelShortLabels = new string[]
    {
        "PIERNA\n-25% VEL",
        "MANO\nQTE MÁX 3",
        "VISIÓN\n-40%",
        "CURACIÓN\n+50 HP"
    };

    private bool isSpinning = false;
    private bool outcomeResolved = false;
    private float spinTimer = 0f;
    private float startAngle = 0f;
    private float targetAngle = 0f;

    void Start()
    {
        // Nota: Ya no sobrescribimos state.currentHP = 75f para conservar el HP real del jugador

        if (verdictPanel != null)
            verdictPanel.SetActive(false);

        if (spinButton != null)
            spinButton.onClick.AddListener(StartSpin);

        if (resultText != null)
            resultText.text = "PULSA [ESPACIO] O EL BOTÓN PARA GIRAR";

        BuildWheelLabels();
    }

    private void BuildWheelLabels()
    {
        if (labelsContainer == null) return;

        for (int i = labelsContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(labelsContainer.GetChild(i).gameObject);
        }

        for (int i = 0; i < 4; i++)
        {
            GameObject labelObj = new GameObject($"Etiqueta_Sector_{i}");
            labelObj.transform.SetParent(labelsContainer, false);

            RectTransform rect = labelObj.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(180f, 90f);

            float clockwiseDeg = i * 90f + 45f;
            float rad = clockwiseDeg * Mathf.Deg2Rad;

            rect.anchoredPosition = new Vector2(Mathf.Sin(rad) * labelRadius, Mathf.Cos(rad) * labelRadius);
            rect.localEulerAngles = new Vector3(0f, 0f, -clockwiseDeg);

            TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
            tmp.text = wheelShortLabels[i];
            tmp.fontSize = labelFontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = (i == 3) ? new Color(0.25f, 0.95f, 0.45f) : new Color(1f, 0.85f, 0.85f);
        }
    }

    void Update()
    {
        // Con el tiempo detenido (pausa o presentación) no se puede girar la ruleta
        if (Keyboard.current != null && Time.timeScale > 0f)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame && !isSpinning && !outcomeResolved && !state.isEliminated)
            {
                StartSpin();
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Tecla 0: Reiniciar escena para volver a probar
            if (Keyboard.current.digit0Key.wasPressedThisFrame)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
#endif
        }

        if (!isSpinning) return;

        spinTimer += Time.deltaTime;
        float t = Mathf.Clamp01(spinTimer / spinDuration);

        // Curva de suspenso: frena muy despacio en el tramo final (potencia 5)
        float easedT = 1f - Mathf.Pow(1f - t, suspenseCurvePower);
        float currentAngle = Mathf.Lerp(startAngle, targetAngle, easedT);

        if (wheelDisc != null)
            wheelDisc.localEulerAngles = new Vector3(0f, 0f, currentAngle);

        // Cambiar el texto superior en los últimos segundos para aumentar la tensión
        if (t > 0.65f && resultText != null)
        {
            resultText.text = "DETENIÉNDOSE...";
            resultText.color = new Color(1f, 0.8f, 0.2f);
        }

        if (t >= 1f)
        {
            isSpinning = false;
            outcomeResolved = true;
            if (spinButton != null) spinButton.interactable = false;
            ResolveWheelOutcome(currentAngle);
        }
    }

    public void StartSpin()
    {
        if (isSpinning || outcomeResolved || state.isEliminated) return;

        if (verdictPanel != null)
            verdictPanel.SetActive(false);

        isSpinning = true;
        spinTimer = 0f;
        if (spinButton != null) spinButton.interactable = false;
        if (resultText != null)
        {
            resultText.text = "GIRANDO...";
            resultText.color = Color.white;
        }

        startAngle = wheelDisc != null ? wheelDisc.localEulerAngles.z : 0f;
        int fullSpins = Random.Range(minFullSpins, maxFullSpins + 1);

        int chosenSector = Random.Range(0, 4);
        float angleInsideSector = Random.Range(10f, 80f);
        float desiredAngleZ = chosenSector * 90f + angleInsideSector;

        float currentNormalized = ((startAngle % 360f) + 360f) % 360f;
        float deltaClockwise = (currentNormalized - desiredAngleZ + 360f) % 360f;

        targetAngle = startAngle - (fullSpins * 360f + deltaClockwise);
    }

    private void ResolveWheelOutcome(float finalAngleZ)
    {
        float normalizedAngle = ((finalAngleZ % 360f) + 360f) % 360f;
        int sectorIndex = Mathf.FloorToInt(normalizedAngle / 90f) % 4;

        ApplyOutcome(sectorIndex);
    }

    private void ApplyOutcome(int index)
    {
        Color feedbackColor = new Color(0.95f, 0.25f, 0.25f); // Rojo intenso para mutilación

        switch (index)
        {
            case 0: // PIERNA
                state.hasLegNecrosis = true;
                break;

            case 1: // MANO
                state.hasHandInjury = true;
                break;

            case 2: // VISIÓN
                state.hasTunnelVision = true;
                break;

            case 3: // CURACIÓN
                state.currentHP = Mathf.Min(state.maxHP, state.currentHP + healAmount);
                if (state.hasLegNecrosis) state.hasLegNecrosis = false;
                else if (state.hasHandInjury) state.hasHandInjury = false;
                else if (state.hasTunnelVision) state.hasTunnelVision = false;

                feedbackColor = new Color(0.2f, 0.9f, 0.45f); // Verde brillante para cura
                break;
        }

        if (resultText != null)
        {
            resultText.text = verdictTitles[index];
            resultText.color = feedbackColor;
        }

        // Mostrar el cartel grande con el título y la explicación de implicaciones
        if (verdictPanel != null)
        {
            verdictPanel.SetActive(true);
            if (verdictTitleText != null)
            {
                verdictTitleText.text = verdictTitles[index];
                verdictTitleText.color = feedbackColor;
            }
            if (verdictDescText != null)
            {
                verdictDescText.text = verdictDescriptions[index];
            }
        }

        Debug.Log($"[RULETA] {verdictTitles[index]} | HP: {state.currentHP}");
        GameEvents.NotificarEstadoActualizado();
        Invoke(nameof(AvanzarACondena), 3.5f);
    }

    private void AvanzarACondena()
    {
        GameEvents.SolicitarCambioEscena("Nivel5_Condena_Proto");
    }
}