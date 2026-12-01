using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MutualManager : MonoBehaviour
{
    [Header("Referencias de Escena (Se auto-detectan si quedan vacías)")]
    public LaberintoCursorController laberintoPlayer;
    public Laberinto3DController laberinto3DPlayer;
    public CondenaElectricaController condenaPlayer;
    public RuletaCastigoController ruletaPlayer;

    [Header("Componentes del HUD")]
    public TextMeshProUGUI timerText;
    public Transform cardsContainer;              // El PanelHUDMutuo
    public GameObject playerCardPrefab;           // El Prefab TarjetaJugador

    [Header("Simulación de Rivales (Para Demo Greyboxing)")]
    public bool simulateRivals = true;

    private List<PlayerState> allPlayers = new List<PlayerState>();
    private List<CardUI> cardUIs = new List<CardUI>();
    private float rivalEventTimer = 0f;

    // Parpadeo rojo de la tarjeta del jugador al recibir daño (reacciona a GameEvents.OnJugadorDaniado)
    private static readonly Color ColorTarjetaLocal = new Color(0.12f, 0.22f, 0.28f, 0.95f);
    private static readonly Color ColorTarjetaRival = new Color(0.08f, 0.08f, 0.10f, 0.85f);
    private static readonly Color ColorTarjetaDanio = new Color(0.65f, 0.08f, 0.08f, 0.95f);
    private static readonly Color ColorTarjetaCura = new Color(0.10f, 0.55f, 0.25f, 0.95f);
    private const float DuracionParpadeo = 0.3f;
    private float parpadeoDanio = 0f;
    private float parpadeoCura = 0f;

    private class CardUI
    {
        public Image background;
        public TextMeshProUGUI nameHpText;
        public Slider hpSlider;
        public Image fillImage;
        public TextMeshProUGUI statusText;
    }

    private void OnEnable()
    {
        GameEvents.OnJugadorDaniado += AlDaniarJugador;
        GameEvents.OnColeccionableRecogido += AlRecogerColeccionable;
    }

    private void OnDisable()
    {
        GameEvents.OnJugadorDaniado -= AlDaniarJugador;
        GameEvents.OnColeccionableRecogido -= AlRecogerColeccionable;
    }

    private void AlDaniarJugador(float cantidad, float vidaRestante, string fuente)
    {
        if (cantidad > 0f) parpadeoDanio = DuracionParpadeo;
    }

    private void AlRecogerColeccionable(string tipo, float valor)
    {
        parpadeoCura = DuracionParpadeo * 2f;
    }

    void Start()
    {
        // Auto-detectar los controladores si no están arrastrados en el Inspector
        if (laberintoPlayer == null) laberintoPlayer = FindAnyObjectByType<LaberintoCursorController>();
        if (laberinto3DPlayer == null) laberinto3DPlayer = FindAnyObjectByType<Laberinto3DController>();
        if (condenaPlayer == null) condenaPlayer = FindAnyObjectByType<CondenaElectricaController>();
        if (ruletaPlayer == null) ruletaPlayer = FindAnyObjectByType<RuletaCastigoController>();

        if (GameSessionManager.Instance != null)
        {
            allPlayers = GameSessionManager.Instance.jugadores;
            PlayerState estadoPersistenteP1 = GameSessionManager.Instance.GetJugadorLocal();

            if (laberintoPlayer != null) laberintoPlayer.state = estadoPersistenteP1;
            if (laberinto3DPlayer != null) laberinto3DPlayer.state = estadoPersistenteP1;
            if (condenaPlayer != null) condenaPlayer.state = estadoPersistenteP1;
            if (ruletaPlayer != null) ruletaPlayer.state = estadoPersistenteP1;
        }
        else
        {
            PlayerState activeLocalState = null;
            if (laberintoPlayer != null) activeLocalState = laberintoPlayer.state;
            else if (laberinto3DPlayer != null) activeLocalState = laberinto3DPlayer.state;
            else if (condenaPlayer != null) activeLocalState = condenaPlayer.state;
            else if (ruletaPlayer != null) activeLocalState = ruletaPlayer.state;

            if (activeLocalState == null) activeLocalState = new PlayerState();
            activeLocalState.playerName = "P1 · TÚ (Andrés O.)";

            allPlayers.Add(activeLocalState);
            allPlayers.Add(new PlayerState { playerName = "P2 · Alberto T.", currentHP = 100f });
            allPlayers.Add(new PlayerState { playerName = "P3 · Judy S.", currentHP = 100f });
        }

        foreach (Transform child in cardsContainer)
        {
            Destroy(child.gameObject);
        }
        cardUIs.Clear();

        for (int i = 0; i < allPlayers.Count; i++)
        {
            GameObject cardObj = Instantiate(playerCardPrefab, cardsContainer);

            Image cardBg = cardObj.GetComponent<Image>();
            if (cardBg != null)
            {
                cardBg.color = (i == 0) ? ColorTarjetaLocal : ColorTarjetaRival;
            }

            CardUI ui = new CardUI
            {
                background = cardBg,
                nameHpText = cardObj.transform.Find("TxtNombreHP").GetComponent<TextMeshProUGUI>(),
                hpSlider = cardObj.transform.Find("BarraVida").GetComponent<Slider>(),
                statusText = cardObj.transform.Find("TxtEstado").GetComponent<TextMeshProUGUI>()
            };
            ui.fillImage = ui.hpSlider.fillRect.GetComponent<Image>();
            cardUIs.Add(ui);
        }
    }

    void Update()
    {
        // Parpadeo de daño en la tarjeta del jugador local
        if (cardUIs.Count > 0 && cardUIs[0].background != null)
        {
            if (parpadeoDanio > 0f) parpadeoDanio -= Time.deltaTime;
            if (parpadeoCura > 0f) parpadeoCura -= Time.deltaTime;

            Color color = ColorTarjetaLocal;
            if (parpadeoCura > 0f) color = Color.Lerp(color, ColorTarjetaCura, Mathf.Clamp01(parpadeoCura / DuracionParpadeo));
            if (parpadeoDanio > 0f) color = Color.Lerp(color, ColorTarjetaDanio, Mathf.Clamp01(parpadeoDanio / DuracionParpadeo));
            cardUIs[0].background.color = color;
        }

        // Mantener enlazada la referencia de memoria del jugador local
        if (allPlayers.Count > 0)
        {
            if (laberintoPlayer != null && laberintoPlayer.state != allPlayers[0])
                laberintoPlayer.state = allPlayers[0];
            else if (laberinto3DPlayer != null && laberinto3DPlayer.state != allPlayers[0])
                laberinto3DPlayer.state = allPlayers[0];
            else if (condenaPlayer != null && condenaPlayer.state != allPlayers[0])
                condenaPlayer.state = allPlayers[0];
            else if (ruletaPlayer != null && ruletaPlayer.state != allPlayers[0])
                ruletaPlayer.state = allPlayers[0];
        }

        if (timerText != null)
        {
            if (laberintoPlayer != null)
            {
                timerText.text = $"TIEMPO: {laberintoPlayer.remainingTime:F1}s";
                timerText.color = laberintoPlayer.remainingTime <= 5f ? Color.red : new Color(0.82f, 0.82f, 0.82f);
            }
            else if (laberinto3DPlayer != null)
            {
                timerText.text = $"TIEMPO: {laberinto3DPlayer.remainingTime:F1}s";
                timerText.color = laberinto3DPlayer.remainingTime <= 5f ? Color.red : new Color(0.82f, 0.82f, 0.82f);
            }
            else if (condenaPlayer != null)
            {
                timerText.text = $"QTE: {condenaPlayer.completedQTEs}/{condenaPlayer.targetQTEsToSurvive} · AGUA: {condenaPlayer.waterLevel * 10f:F0}%";
                timerText.color = condenaPlayer.waterLevel >= 7f ? Color.red : new Color(0.82f, 0.82f, 0.82f);
            }
            else if (ruletaPlayer != null)
            {
                timerText.text = "SALA DE CASTIGO · RULETA";
                timerText.color = new Color(0.82f, 0.82f, 0.82f);
            }
        }

        bool isLocalWon = (laberintoPlayer != null && laberintoPlayer.hasReachedGoal) ||
                          (laberinto3DPlayer != null && laberinto3DPlayer.hasReachedGoal) ||
                          (condenaPlayer != null && condenaPlayer.hasSurvived);

        bool isLocalEliminated = allPlayers.Count > 0 && allPlayers[0].isEliminated;

        if (simulateRivals && ruletaPlayer == null && !isLocalWon && !isLocalEliminated)
        {
            rivalEventTimer += Time.deltaTime;
            if (rivalEventTimer >= 2.2f)
            {
                rivalEventTimer = 0f;
                int randomRival = Random.Range(1, allPlayers.Count);
                if (!allPlayers[randomRival].isEliminated && Random.value > 0.35f)
                {
                    allPlayers[randomRival].TakeDamage(Random.Range(8f, 16f));
                }
            }
        }

        for (int i = 0; i < allPlayers.Count; i++)
        {
            PlayerState p = allPlayers[i];
            CardUI ui = cardUIs[i];

            ui.hpSlider.value = p.currentHP;

            if (p.isEliminated)
            {
                ui.nameHpText.text = $"{p.playerName}  [0%]";
                ui.fillImage.color = Color.gray;
                ui.statusText.text = "[ELIMINADO]";
                ui.statusText.color = Color.red;
                continue;
            }

            ui.nameHpText.text = $"{p.playerName}  [{Mathf.CeilToInt(p.currentHP)}%]";

            if (p.currentHP > 50f) ui.fillImage.color = new Color(0.18f, 0.80f, 0.44f);
            else if (p.currentHP > 25f) ui.fillImage.color = new Color(0.95f, 0.61f, 0.07f);
            else ui.fillImage.color = new Color(0.75f, 0.15f, 0.15f);

            List<string> tags = new List<string>();
            if (p.hasLegNecrosis) tags.Add("[Pierna Dañada: Vel -25%]");
            if (p.hasHandInjury) tags.Add("[Mano Dañada: QTE Límite 3]");
            if (p.hasTunnelVision) tags.Add("[Trauma Ocular: Visión -40%]");

            if (i == 0 && isLocalWon)
            {
                ui.statusText.text = "[A SALVO · PRUEBA SUPERADA]";
                ui.statusText.color = Color.green;
            }
            else if (tags.Count > 0)
            {
                ui.statusText.text = string.Join(" ", tags);
                ui.statusText.color = new Color(1f, 0.45f, 0.45f);
            }
            else
            {
                ui.statusText.text = "[ESTADO: SANO]";
                ui.statusText.color = new Color(0.7f, 0.7f, 0.7f);
            }
        }
    }
}