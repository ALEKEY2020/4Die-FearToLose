using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Botón "Continuar" del menú principal. Ponlo en un Button: se activa solo si hay una partida
/// guardada y al pulsarlo restaura la partida (GameSessionManager.ContinuarPartida).
/// No hace falta configurar nada en el OnClick del Inspector.
/// </summary>
[RequireComponent(typeof(Button))]
public class BotonContinuar : MonoBehaviour
{
    [Tooltip("Si está marcado, el botón se oculta cuando no hay partida; si no, solo se desactiva.")]
    public bool ocultarSinPartida = false;

    private Button boton;

    private void Awake()
    {
        boton = GetComponent<Button>();
        boton.onClick.AddListener(Continuar);
    }

    private void Start()
    {
        bool hayPartida = GameSessionManager.Instance != null && GameSessionManager.Instance.HayPartidaGuardada;
        boton.interactable = hayPartida;

        if (ocultarSinPartida)
        {
            gameObject.SetActive(hayPartida);
            return;
        }

        // CustomButtonEffect pinta el botón con su propio color y anula el aspecto "desactivado" del Button,
        // así que se atenúa con un CanvasGroup (que además evita el efecto de hover).
        CanvasGroup grupo = GetComponent<CanvasGroup>();
        if (grupo == null) grupo = gameObject.AddComponent<CanvasGroup>();
        grupo.alpha = hayPartida ? 1f : 0.35f;
        grupo.interactable = hayPartida;
        grupo.blocksRaycasts = hayPartida;
    }

    private void Continuar()
    {
        if (GameSessionManager.Instance != null)
            GameSessionManager.Instance.ContinuarPartida();
    }
}
