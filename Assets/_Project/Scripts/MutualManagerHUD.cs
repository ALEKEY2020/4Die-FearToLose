using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MutualManager : MonoBehaviour
{
    [Header("Referencias de Escena (Conecta solo la activa)")]
    public LaberintoCursorController laberintoPlayer;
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

    private class CardUI
    {
        public TextMeshProUGUI nameHpText;
        public Slider hpSlider;
        public Image fillImage;
        public TextMeshProUGUI statusText;
    }

    void Start()
    {
        // Detectar cuál de los 3 controladores está activo en la escena actual
        PlayerState activeLocalState = null;

        if (laberintoPlayer != null) activeLocalState = laberintoPlayer.state;
        else if (condenaPlayer != null) activeLocalState = condenaPlayer.state;
        else if (ruletaPlayer != null) activeLocalState = ruletaPlayer.state;

        if (activeLocalState != null)
        {
            activeLocalState.playerName = "P1 · TÚ (Andrés O.)";
            allPlayers.Add(activeLocalState);
        }

        // Registrar a los otros 3 competidores
        allPlayers.Add(new PlayerState { playerName = "P2 · Alberto T.", currentHP = 100f });
        allPlayers.Add(new PlayerState { playerName = "P3 · Judy S.", currentHP = 100f, hasLegNecrosis = true });
        allPlayers.Add(new PlayerState { playerName = "P4 · Sujeto 04", currentHP = 85f, hasHandInjury = true });

        // Instanciar las 4 tarjetas en el panel derecho
        foreach (var p in allPlayers)
        {
            GameObject cardObj = Instantiate(playerCardPrefab, cardsContainer);
            CardUI ui = new CardUI
            {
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
        // Actualizar reloj/estado superior si existe en la escena
        if (timerText != null)
        {
            if (laberintoPlayer != null)
            {
                timerText.text = $"TIEMPO: {laberintoPlayer.remainingTime:F1}s";
                timerText.color = laberintoPlayer.remainingTime <= 5f ? Color.red : new Color(0.82f, 0.82f, 0.82f);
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

        // Verificar si el jugador local ganó o fue eliminado
        bool isLocalWon = (laberintoPlayer != null && laberintoPlayer.hasReachedGoal) ||
                          (condenaPlayer != null && condenaPlayer.hasSurvived);

        bool isLocalEliminated = (laberintoPlayer != null && laberintoPlayer.state.isEliminated) ||
                                 (condenaPlayer != null && condenaPlayer.state.isEliminated) ||
                                 (ruletaPlayer != null && ruletaPlayer.state.isEliminated);

        // Simular actividad de rivales (en la Ruleta no reciben daño continuo por tiempo)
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

        // Refrescar visualmente las 4 tarjetas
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