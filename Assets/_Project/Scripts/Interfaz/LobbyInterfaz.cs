using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Interfaz de la Sala de Contención (MenuLobby): expediente del personaje elegido (datos del GDD),
/// botones VOLVER y COMENZAR LAS PRUEBAS con el estilo del menú, y ayuda de controles.
/// Reemplaza al botón antiguo "Iniciar partida local". Se añade sola desde <see cref="LobbyCharacterSelector"/>.
/// Atajos: Enter = comenzar, Esc = volver al menú.
/// </summary>
public class LobbyInterfaz : MonoBehaviour
{
    private struct Expediente
    {
        public string numero, nombre, alias, datos, historia, desaparicion;
    }

    // Resumen de los perfiles de la sección 2.2 del GDD
    private static readonly Expediente[] Expedientes =
    {
        new Expediente
        {
            numero = "EXPEDIENTE 01", nombre = "ALBERTO TORRES", alias = "\"El Veterano Pragmático\"",
            datos = "52 años  ·  Exjefe de seguridad privada  ·  Viudo",
            historia = "Gastó sus ahorros en el tratamiento de su esposa y su empresa lo dejó sin pensión. " +
                       "Si muere aquí, nadie pagará sus deudas ni los estudios de su hija.",
            desaparicion = "Visto por última vez: 14 de octubre, 02:15 AM — Muelle de Carga 4"
        },
        new Expediente
        {
            numero = "EXPEDIENTE 02", nombre = "JUDY SALGADO", alias = "\"La Analista Quebrada\"",
            datos = "28 años  ·  Auditora financiera  ·  Tutora de su hermano menor",
            historia = "Descubrió el desvío de los fondos de pensiones de Tirnuz y la borraron del sistema. " +
                       "Su hermano depende de ella para seguir con sus terapias.",
            desaparicion = "Vista por última vez: 29 de octubre, 21:40 PM — Estacionamiento B2"
        },
        new Expediente
        {
            numero = "EXPEDIENTE 03", nombre = "ANDRÉS ORTIZ", alias = "\"El Ingenuo al Límite\"",
            datos = "23 años  ·  Estudiante de Computación y repartidor nocturno",
            historia = "Doblaba turnos de madrugada para salvar del embargo el taller de su padre enfermo. " +
                       "Volvía a casa bajo la lluvia cuando escuchó al gato.",
            desaparicion = "Visto por última vez: 02 de noviembre, 00:50 AM — Acceso Subterráneo Sur"
        },
    };

    // Posición del expediente (en píxeles de una pantalla de 1920x1080, medidos desde arriba)
    private const float PanelY = -170f;
    private const float PanelAlto = 200f;

    private LobbyCharacterSelector selector;
    private LobbyLocalBridge puente;
    private CanvasGroup grupoExpediente;
    private TextMeshProUGUI txtNumero, txtNombre, txtAlias, txtDatos, txtHistoria, txtDesaparicion;
    private Button btnComenzar, btnVolver;
    private Coroutine animacion;
    private bool saliendo;

    private void Start()
    {
        selector = GetComponent<LobbyCharacterSelector>();
        puente = FindAnyObjectByType<LobbyLocalBridge>();

        OcultarBotonAntiguo();
        Construir();

        if (selector != null)
        {
            selector.OnSeleccionCambiada += MostrarExpediente;
            MostrarExpediente(selector.IndiceActual);
        }
    }

    private void OnDestroy()
    {
        if (selector != null) selector.OnSeleccionCambiada -= MostrarExpediente;
    }

    private static void OcultarBotonAntiguo()
    {
        foreach (Button b in FindObjectsByType<Button>(FindObjectsSortMode.None))
            if (b.name == "BtnIniciarPartida") b.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ Construcción

    private void Construir()
    {
        ConfigInterfaz config = ConfigInterfaz.Actual;

        // Canvas propio para no depender de cómo esté configurado el Canvas de la escena
        GameObject goCanvas = new GameObject("InterfazLobby", typeof(RectTransform));
        Canvas canvas = goCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler escalador = goCanvas.AddComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;
        goCanvas.AddComponent<GraphicRaycaster>();
        UIFabrica.AsegurarEventSystem();

        // --- Expediente: en la franja libre entre el título y las cabezas de los personajes
        Image fondo = UIFabrica.CrearImagen("Expediente", goCanvas.transform, new Color(0.03f, 0.03f, 0.04f, 0.82f));
        RectTransform panel = fondo.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.sizeDelta = new Vector2(1040f, PanelAlto);
        panel.anchoredPosition = new Vector2(0f, PanelY);
        grupoExpediente = fondo.gameObject.AddComponent<CanvasGroup>();

        // Franja roja a la izquierda, como una carpeta de archivo
        Image franja = UIFabrica.CrearImagen("Franja", panel, config.colorAcento);
        franja.rectTransform.anchorMin = new Vector2(0f, 0f);
        franja.rectTransform.anchorMax = new Vector2(0f, 1f);
        franja.rectTransform.pivot = new Vector2(0f, 0.5f);
        franja.rectTransform.sizeDelta = new Vector2(8f, 0f);
        franja.rectTransform.anchoredPosition = Vector2.zero;

        txtNumero = Linea("Numero", panel, 20f, -12f, 26f, false, config.colorAcento);
        txtNombre = Linea("Nombre", panel, 50f, -34f, 56f, true, config.colorTexto);
        txtAlias = Linea("Alias", panel, 24f, -34f, 30f, false, new Color(0.75f, 0.75f, 0.75f));
        txtAlias.alignment = TextAlignmentOptions.TopRight; // El alias va a la derecha, en la línea del nombre
        txtDatos = Linea("Datos", panel, 23f, -92f, 28f, false, config.colorTexto);
        txtHistoria = Linea("Historia", panel, 21f, -122f, 48f, false, new Color(0.8f, 0.8f, 0.8f));
        txtDesaparicion = Linea("Desaparicion", panel, 18f, -172f, 22f, false, new Color(0.55f, 0.55f, 0.55f));

        // --- Ayuda de controles (abajo al centro, pequeña)
        TextMeshProUGUI ayuda = UIFabrica.CrearTexto("Ayuda", goCanvas.transform,
            "A / D  o  clic para elegir      ·      Enter para comenzar", 22f, false, new Color(0.6f, 0.6f, 0.6f));
        ayuda.rectTransform.anchorMin = ayuda.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        ayuda.rectTransform.sizeDelta = new Vector2(900f, 40f);
        ayuda.rectTransform.anchoredPosition = new Vector2(0f, 40f);

        // --- Botones
        btnVolver = UIFabrica.CrearBoton("BtnVolver", goCanvas.transform, "VOLVER", Volver);
        Esquina(btnVolver, new Vector2(0f, 0f), new Vector2(60f, 60f), new Vector2(240f, 64f));

        btnComenzar = UIFabrica.CrearBoton("BtnComenzar", goCanvas.transform, "COMENZAR LAS PRUEBAS", Comenzar);
        Esquina(btnComenzar, new Vector2(1f, 0f), new Vector2(-60f, 60f), new Vector2(440f, 64f));
    }

    /// <summary>Texto alineado a la izquierda dentro del expediente, a una altura fija desde arriba.</summary>
    private static TextMeshProUGUI Linea(string nombre, RectTransform panel, float tamano, float y, float alto,
                                         bool titulo, Color color)
    {
        TextMeshProUGUI t = UIFabrica.CrearTexto(nombre, panel, "", tamano, titulo, color);
        t.alignment = TextAlignmentOptions.TopLeft;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(36f, 0f);
        rt.offsetMax = new Vector2(-30f, 0f);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, alto);
        return t;
    }

    private static void Esquina(Button boton, Vector2 ancla, Vector2 posicion, Vector2 tamano)
    {
        RectTransform rt = (RectTransform)boton.transform;
        rt.anchorMin = rt.anchorMax = ancla;
        rt.pivot = ancla;
        rt.sizeDelta = tamano;
        rt.anchoredPosition = posicion;
    }

    // ------------------------------------------------------------------ Comportamiento

    private void MostrarExpediente(int indice)
    {
        if (indice < 0 || indice >= Expedientes.Length) return;
        Expediente e = Expedientes[indice];
        txtNumero.text = e.numero;
        txtNombre.text = e.nombre;
        txtAlias.text = e.alias;
        txtDatos.text = e.datos;
        txtHistoria.text = e.historia;
        txtDesaparicion.text = e.desaparicion;

        if (animacion != null) StopCoroutine(animacion);
        animacion = StartCoroutine(AparecerExpediente());
    }

    private IEnumerator AparecerExpediente()
    {
        RectTransform rt = (RectTransform)grupoExpediente.transform;
        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.25f;
            grupoExpediente.alpha = k;
            rt.anchoredPosition = new Vector2(Mathf.Lerp(-30f, 0f, k), PanelY);
            yield return null;
        }
        grupoExpediente.alpha = 1f;
        rt.anchoredPosition = new Vector2(0f, PanelY);
    }

    private void Update()
    {
        Keyboard teclado = Keyboard.current;
        if (teclado == null || saliendo) return;
        if (teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame) Comenzar();
        else if (teclado.escapeKey.wasPressedThisFrame) Volver();
    }

    private void Comenzar()
    {
        if (saliendo) return;
        saliendo = true;
        if (puente != null) puente.IniciarPartidaLocal();
        else GameEvents.SolicitarCambioEscena("Nivel3_3D");
    }

    private void Volver()
    {
        if (saliendo) return;
        saliendo = true;
        if (puente != null) puente.VolverAlMenu();
        else GameEvents.SolicitarCambioEscena("MenuScene");
    }
}
