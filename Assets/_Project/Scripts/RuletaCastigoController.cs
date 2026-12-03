using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class RuletaCastigoController : MonoBehaviour
{
    [Header("Estado del Jugador")]
    public PlayerState state = new PlayerState();

    [Header("Interacción por Proximidad y Tiempo Límite (45s)")]
    public Transform jugador;
    public float distanciaInteraccion = 3.2f;
    public Key teclaInteraccion = Key.E;
    public float tiempoLimiteRuleta = 45f;

    [Header("Cámara y Sensibilidad en Ruleta")]
    public CamaraTerceraPersonaLaberinto camaraRuleta;
    [Range(0.02f, 1.5f)]
    public float sensibilidadCamara = 0.18f;

    [Header("Referencias de la Ruleta 3D")]
    public Transform wheelDisc;
    public Vector3 ejeRotacion = new Vector3(0f, 1f, 0f);
    public bool mostrarEtiquetasEnDisco = true;

    [Header("Referencias UI (Opcionales - se crean solas si están vacías)")]
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI resultText;
    public GameObject verdictPanel;
    public TextMeshProUGUI verdictTitleText;
    public TextMeshProUGUI verdictDescText;

    [Header("Parámetros de Giro y Suspenso")]
    public float spinDuration = 5.5f;
    [Range(2f, 7f)]
    public float suspenseCurvePower = 5f;
    public int minFullSpins = 5;
    public int maxFullSpins = 8;
    public float healAmount = 50f;
    public string siguienteEscena = "Nivel5_Condena_Proto";

    private readonly string[] verdictTitles = new string[]
    {
        "NECROSIS DE PIERNA",
        "CORTE EN MANO",
        "TRAUMA OCULAR",
        "INDULTO Y CURACIÓN"
    };

    private readonly string[] verdictDescriptions = new string[]
    {
        "Daño muscular severo en tus extremidades inferiores.\n\nIMPLICACIÓN: Tu velocidad de desplazamiento se reduce un 25% y tu respuesta al girar será más torpe en las pruebas restantes.",
        "Laceración profunda en tu mano dominante.\n\nIMPLICACIÓN: Pierdes precisión y reflejos. En la Condena Eléctrica tu margen máximo de fallos baja de 5 a solo 3 errores.",
        "Hemorragia interna en el nervio óptico.\n\nIMPLICACIÓN: Sufres visión de túnel permanente. El 40% exterior de tu pantalla quedará oscurecido durante los últimos 3 niveles.",
        "Suerte absoluta en la sala de castigo.\n\nIMPLICACIÓN: Recibes atención médica de emergencia. Recuperas hasta +50 HP y se elimina una secuela activa si tenías alguna."
    };

    private readonly string[] wheelShortLabels = new string[]
    {
        "PIERNA\n-25% VEL",
        "MANO\nQTE MÁX 3",
        "VISIÓN\n-40%",
        "CURACIÓN\n+50 HP"
    };

    private readonly Color[] sectorColors = new Color[]
    {
        new Color(0.55f, 0.14f, 0.58f),
        new Color(0.82f, 0.30f, 0.10f),
        new Color(0.68f, 0.10f, 0.14f),
        new Color(0.14f, 0.65f, 0.32f)
    };

    private bool isSpinning = false;
    private bool outcomeResolved = false;
    private float spinTimer = 0f;
    private float tiempoRestante;
    private Quaternion startRotation;
    private float totalSpinDegrees = 0f;
    private int chosenSector = 0;
    private Transform[] placasSectores = new Transform[4];

    void Start()
    {
        tiempoLimiteRuleta = 45f;
        tiempoRestante = tiempoLimiteRuleta;

        if (jugador == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) jugador = playerObj.transform;
        }

        AplicarSensibilidadCamara();

        Laberinto3DController labResidual = FindFirstObjectByType<Laberinto3DController>();
        if (labResidual != null) labResidual.enabled = false;

        ConstruirUISiNoExiste();

        if (mostrarEtiquetasEnDisco)
            GenerarEtiquetasEnDisco3D();

        if (verdictPanel != null)
            verdictPanel.SetActive(false);

        if (resultText != null)
            resultText.text = "";
    }

    private void AplicarSensibilidadCamara()
    {
        if (camaraRuleta == null && Camera.main != null)
        {
            camaraRuleta = Camera.main.GetComponent<CamaraTerceraPersonaLaberinto>();
        }

        if (camaraRuleta != null)
        {
            if (camaraRuleta.objetivo == null && jugador != null)
                camaraRuleta.objetivo = jugador;

            camaraRuleta.sensibilidadMouse = sensibilidadCamara;
        }
    }

    private void OnValidate()
    {
        if (camaraRuleta != null)
        {
            camaraRuleta.sensibilidadMouse = sensibilidadCamara;
        }
    }

    private void GenerarEtiquetasEnDisco3D()
    {
        if (wheelDisc == null) return;

        Vector3 puntoObservador = (jugador != null)
            ? jugador.position
            : (Camera.main != null ? Camera.main.transform.position : wheelDisc.position - Vector3.forward);

        Vector3 dirHaciaFrente = (puntoObservador - wheelDisc.position).normalized;
        float signoCara = Vector3.Dot(wheelDisc.up, dirHaciaFrente) >= 0f ? 1f : -1f;
        float offsetCaraY = 1.02f * signoCara;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        for (int i = 0; i < 4; i++)
        {
            float anguloCentro = i * 90f + 45f;
            float rad = anguloCentro * Mathf.Deg2Rad;
            Vector3 posLocal = new Vector3(Mathf.Sin(rad) * 0.27f, offsetCaraY, Mathf.Cos(rad) * 0.27f);

            GameObject placa = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            placa.name = $"PlacaColor_{i}";
            Destroy(placa.GetComponent<Collider>());
            placa.transform.SetParent(wheelDisc, false);
            placa.transform.localPosition = posLocal;
            placa.transform.localScale = new Vector3(0.32f, 0.02f, 0.32f);

            Material mat = new Material(shader);
            mat.color = sectorColors[i];
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", sectorColors[i]);
            placa.GetComponent<MeshRenderer>().material = mat;

            placasSectores[i] = placa.transform;

            GameObject txtObj = new GameObject($"TextoSector_{i}");
            txtObj.transform.SetParent(wheelDisc, false);
            txtObj.transform.localPosition = posLocal + new Vector3(0f, 0.04f * signoCara, 0f);
            txtObj.transform.localRotation = Quaternion.Euler(signoCara > 0 ? 90f : -90f, anguloCentro, 0f);

            Vector3 s = wheelDisc.localScale;
            txtObj.transform.localScale = new Vector3(
                1f / Mathf.Max(0.01f, s.x),
                1f / Mathf.Max(0.01f, s.z),
                1f / Mathf.Max(0.01f, s.y));

            TextMeshPro tmp = txtObj.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null)
                tmp.font = TMP_Settings.defaultFontAsset;

            tmp.text = wheelShortLabels[i];
            tmp.fontSize = 1.35f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(0.95f, 0.65f);
        }
    }

    private void ConstruirUISiNoExiste()
    {
        if (timerText == null)
        {
            TextMeshProUGUI[] textos = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var txt in textos)
            {
                if (txt != null && !string.IsNullOrEmpty(txt.text) && txt.text.ToUpper().Contains("TIEMPO"))
                {
                    timerText = txt;
                    break;
                }
            }
        }

        GameObject canvasObj = new GameObject("CanvasRuletaAuto");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObj.AddComponent<GraphicRaycaster>();

        if (timerText == null)
        {
            GameObject timerObj = new GameObject("TxtTiempoRuleta");
            timerObj.transform.SetParent(canvasObj.transform, false);
            RectTransform trt = timerObj.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.94f);
            trt.anchorMax = new Vector2(0.5f, 0.94f);
            trt.sizeDelta = new Vector2(500f, 60f);

            timerText = timerObj.AddComponent<TextMeshProUGUI>();
            timerText.fontSize = 32f;
            timerText.fontStyle = FontStyles.Bold;
            timerText.alignment = TextAlignmentOptions.Center;
            timerText.color = Color.white;
        }

        if (resultText == null)
        {
            GameObject promptObj = new GameObject("TxtPromptInteraccion");
            promptObj.transform.SetParent(canvasObj.transform, false);
            RectTransform rt = promptObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.14f);
            rt.anchorMax = new Vector2(0.5f, 0.14f);
            rt.sizeDelta = new Vector2(850f, 70f);

            resultText = promptObj.AddComponent<TextMeshProUGUI>();
            resultText.fontSize = 30f;
            resultText.fontStyle = FontStyles.Bold;
            resultText.alignment = TextAlignmentOptions.Center;
            resultText.color = Color.white;
        }

        if (verdictPanel == null)
        {
            verdictPanel = new GameObject("PanelVeredictoAuto");
            verdictPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform panelRt = verdictPanel.AddComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(760f, 340f);

            Image bg = verdictPanel.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.06f, 0.08f, 0.92f);

            GameObject titleObj = new GameObject("TxtTituloVeredicto");
            titleObj.transform.SetParent(verdictPanel.transform, false);
            RectTransform titleRt = titleObj.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.5f, 0.78f);
            titleRt.anchorMax = new Vector2(0.5f, 0.78f);
            titleRt.sizeDelta = new Vector2(700f, 70f);

            verdictTitleText = titleObj.AddComponent<TextMeshProUGUI>();
            verdictTitleText.fontSize = 38f;
            verdictTitleText.fontStyle = FontStyles.Bold;
            verdictTitleText.alignment = TextAlignmentOptions.Center;

            GameObject descObj = new GameObject("TxtDescVeredicto");
            descObj.transform.SetParent(verdictPanel.transform, false);
            RectTransform descRt = descObj.AddComponent<RectTransform>();
            descRt.anchorMin = new Vector2(0.5f, 0.36f);
            descRt.anchorMax = new Vector2(0.5f, 0.36f);
            descRt.sizeDelta = new Vector2(680f, 190f);

            verdictDescText = descObj.AddComponent<TextMeshProUGUI>();
            verdictDescText.fontSize = 22f;
            verdictDescText.alignment = TextAlignmentOptions.Center;
            verdictDescText.color = new Color(0.9f, 0.9f, 0.92f);
        }
    }

    void Update()
    {
        // Con el tiempo detenido (pausa o presentación) la ruleta no avanza ni acepta la tecla
        if (Time.timeScale == 0f) return;

        if (!isSpinning && !outcomeResolved && !state.isEliminated)
        {
            tiempoRestante = Mathf.Max(0f, tiempoRestante - Time.deltaTime);

            if (timerText != null)
            {
                timerText.text = $"SENTENCIA AUTOMÁTICA: {tiempoRestante:F1}s";
                timerText.color = (tiempoRestante <= 10f) ? new Color(1f, 0.3f, 0.3f) : Color.white;
            }

            if (tiempoRestante <= 0f)
            {
                StartSpin();
                return;
            }

            if (EstaCercaDeRuleta())
            {
                if (resultText != null)
                {
                    resultText.text = $"PULSA [{teclaInteraccion.ToString().ToUpper()}] PARA GIRAR LA RULETA";
                    resultText.color = new Color(1f, 0.85f, 0.25f);
                }

                if (Keyboard.current != null && Keyboard.current[teclaInteraccion].wasPressedThisFrame)
                {
                    StartSpin();
                }
            }
            else if (resultText != null)
            {
                resultText.text = "ACÉRCATE A LA RULETA DE SENTENCIA";
                resultText.color = new Color(0.75f, 0.75f, 0.75f);
            }
        }

        if (!isSpinning) return;

        spinTimer += Time.deltaTime;
        float t = Mathf.Clamp01(spinTimer / spinDuration);
        float easedT = 1f - Mathf.Pow(1f - t, suspenseCurvePower);
        float currentDegrees = Mathf.Lerp(0f, totalSpinDegrees, easedT);

        if (wheelDisc != null)
            wheelDisc.localRotation = startRotation * Quaternion.AngleAxis(currentDegrees, ejeRotacion);

        if (t > 0.65f && resultText != null)
        {
            resultText.text = "DETENIÉNDOSE...";
            resultText.color = new Color(1f, 0.8f, 0.2f);
        }

        if (t >= 1f)
        {
            isSpinning = false;
            outcomeResolved = true;
            int sectorBajoFlecha = ObtenerSectorMasAlto();
            ApplyOutcome(sectorBajoFlecha);
        }
    }

    private int ObtenerSectorMasAlto()
    {
        int indiceMasAlto = chosenSector;
        float mayorAlturaY = float.MinValue;

        for (int i = 0; i < placasSectores.Length; i++)
        {
            if (placasSectores[i] != null && placasSectores[i].position.y > mayorAlturaY)
            {
                mayorAlturaY = placasSectores[i].position.y;
                indiceMasAlto = i;
            }
        }

        return indiceMasAlto;
    }

    private bool EstaCercaDeRuleta()
    {
        if (jugador == null) return true;
        Vector3 centro = wheelDisc != null ? wheelDisc.position : transform.position;
        return Vector3.Distance(jugador.position, centro) <= distanciaInteraccion;
    }

    public void StartSpin()
    {
        if (isSpinning || outcomeResolved || state.isEliminated) return;

        if (verdictPanel != null)
            verdictPanel.SetActive(false);

        if (timerText != null)
            timerText.gameObject.SetActive(false);

        isSpinning = true;
        spinTimer = 0f;

        if (resultText != null)
        {
            resultText.text = "GIRANDO...";
            resultText.color = Color.white;
        }

        startRotation = wheelDisc != null ? wheelDisc.localRotation : Quaternion.identity;
        int fullSpins = Random.Range(minFullSpins, maxFullSpins + 1);

        chosenSector = Random.Range(0, 4);
        float angleInsideSector = Random.Range(15f, 75f);
        float sectorTargetAngle = chosenSector * 90f + angleInsideSector;

        totalSpinDegrees = -(fullSpins * 360f + sectorTargetAngle);
    }

    private void ApplyOutcome(int index)
    {
        Color feedbackColor = new Color(0.95f, 0.25f, 0.25f);

        switch (index)
        {
            case 0:
                state.hasLegNecrosis = true;
                break;
            case 1:
                state.hasHandInjury = true;
                break;
            case 2:
                state.hasTunnelVision = true;
                break;
            case 3:
                state.currentHP = Mathf.Min(state.maxHP, state.currentHP + healAmount);
                if (state.hasLegNecrosis) state.hasLegNecrosis = false;
                else if (state.hasHandInjury) state.hasHandInjury = false;
                else if (state.hasTunnelVision) state.hasTunnelVision = false;
                feedbackColor = new Color(0.2f, 0.9f, 0.45f);
                break;
        }

        if (resultText != null)
        {
            resultText.text = verdictTitles[index];
            resultText.color = feedbackColor;
        }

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

        Debug.Log($"[RULETA 3D] {verdictTitles[index]} | HP: {state.currentHP}");
        GameEvents.NotificarEstadoActualizado();
        Invoke(nameof(AvanzarACondena), 3.5f);
    }

    private void AvanzarACondena()
    {
        GameEvents.SolicitarCambioEscena(siguienteEscena);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 centro = wheelDisc != null ? wheelDisc.position : transform.position;
        Gizmos.DrawWireSphere(centro, distanciaInteraccion);
    }
}