using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Interfaz que vive durante todo el juego (DontDestroyOnLoad) y se crea sola al arrancar:
///   • Fundido a negro entre escenas (<see cref="CargarEscena"/>).
///   • Presentación de cada prueba al entrar ("PRUEBA 3 · LLAVE A LA LIBERTAD"), con el tiempo pausado.
///   • Pantalla de resultado: "ELIMINADO" o "PRUEBA SUPERADA" (escucha GameEvents).
///   • Contiene el menú de pausa (<see cref="MenuPausa"/>) y el panel de opciones (<see cref="PanelOpciones"/>).
/// </summary>
public class InterfazGlobal : MonoBehaviour
{
    public static InterfazGlobal Instancia { get; private set; }

    private struct Presentacion
    {
        public string antetitulo, titulo, descripcion;
        public Presentacion(string a, string t, string d) { antetitulo = a; titulo = t; descripcion = d; }
    }

    // Texto que aparece al entrar a cada escena jugable
    private static readonly Dictionary<string, Presentacion> Presentaciones = new Dictionary<string, Presentacion>
    {
        { "Nivel3_3D", new Presentacion("PRUEBA 3", "LLAVE A LA LIBERTAD",
            "Llega a la salida antes de que acabe el tiempo.\nNo toques los cristales. No dejes que el Guardián te vea.") },
        { "RuletaCastigo_3D", new Presentacion("SALA DE CASTIGO", "LA RULETA DEL SACRIFICIO",
            "Acércate a la ruleta y pulsa E. Si dudas, la torre decide por ti.") },
        { "RuletaCastigo_Proto", new Presentacion("SALA DE CASTIGO", "LA RULETA DEL SACRIFICIO",
            "La torre decide qué parte de ti pierdes.") },
        { "Nivel5_Condena_Proto", new Presentacion("PRUEBA 4", "CONDENA ELÉCTRICA",
            "Pulsa la tecla correcta antes de que el agua te alcance.") },
    };

    [Header("Tiempos (segundos, no les afecta la pausa)")]
    public float duracionFundido = 0.45f;
    public float duracionPresentacion = 2.4f;

    public bool EnTransicion { get; private set; }
    public bool MostrandoPresentacion { get; private set; }
    public bool MostrandoResultado { get; private set; }
    /// <summary>True si no se debe abrir la pausa (cargando, presentando o mostrando el resultado).</summary>
    public bool Ocupada => EnTransicion || MostrandoPresentacion || MostrandoResultado;

    public Canvas Canvas { get; private set; }
    public MenuPausa Pausa { get; private set; }
    public PanelOpciones Opciones { get; private set; }

    private CanvasGroup fundido;
    private CanvasGroup grupoPresentacion;
    private TextMeshProUGUI txtAntetitulo, txtTitulo, txtDescripcion;
    private CanvasGroup grupoResultado;
    private TextMeshProUGUI txtResultado, txtResultadoDetalle;
    private Coroutine rutinaResultado;

    // ------------------------------------------------------------------ Creación

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CrearAlIniciar()
    {
        if (Instancia != null) return;
        GameObject go = new GameObject("[Interfaz4Die]");
        DontDestroyOnLoad(go);
        go.AddComponent<InterfazGlobal>();
    }

    private void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Destroy(gameObject);
            return;
        }
        Instancia = this;
        Construir();
    }

    private void Construir()
    {
        Canvas = gameObject.AddComponent<Canvas>();
        Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Canvas.sortingOrder = 500; // Por encima del HUD de cada escena
        UnityEngine.UI.CanvasScaler escalador = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
        escalador.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        ConfigInterfaz config = ConfigInterfaz.Actual;

        // --- Presentación de la prueba
        grupoPresentacion = CrearCapa("Presentacion", new Color(0f, 0f, 0f, 0.65f));
        txtAntetitulo = UIFabrica.CrearTexto("Antetitulo", grupoPresentacion.transform, "", 52f, false, config.colorAcento);
        Colocar(txtAntetitulo.rectTransform, 0.66f, 1400f, 80f);
        txtTitulo = UIFabrica.CrearTexto("Titulo", grupoPresentacion.transform, "", 130f, true);
        Colocar(txtTitulo.rectTransform, 0.52f, 1700f, 180f);
        txtDescripcion = UIFabrica.CrearTexto("Descripcion", grupoPresentacion.transform, "", 36f);
        Colocar(txtDescripcion.rectTransform, 0.36f, 1300f, 120f);

        // --- Resultado (eliminado / superado)
        grupoResultado = CrearCapa("Resultado", new Color(0f, 0f, 0f, 0.55f));
        txtResultado = UIFabrica.CrearTexto("TituloResultado", grupoResultado.transform, "", 150f, true);
        Colocar(txtResultado.rectTransform, 0.55f, 1700f, 200f);
        txtResultadoDetalle = UIFabrica.CrearTexto("DetalleResultado", grupoResultado.transform, "", 46f);
        Colocar(txtResultadoDetalle.rectTransform, 0.40f, 1400f, 90f);

        // --- Pausa y opciones
        Opciones = gameObject.AddComponent<PanelOpciones>();
        Opciones.Construir(transform);
        Pausa = gameObject.AddComponent<MenuPausa>();
        Pausa.Construir(transform, this);

        // --- Fundido: siempre lo último, encima de todo. Empieza en negro para el fundido inicial.
        fundido = CrearCapa("Fundido", Color.black);
        fundido.alpha = 1f;
        fundido.blocksRaycasts = true;
    }

    private CanvasGroup CrearCapa(string nombre, Color colorFondo)
    {
        UnityEngine.UI.Image fondo = UIFabrica.CrearImagen(nombre, transform, colorFondo, completa: true);
        CanvasGroup grupo = fondo.gameObject.AddComponent<CanvasGroup>();
        grupo.alpha = 0f;
        grupo.blocksRaycasts = false;
        grupo.interactable = false;
        return grupo;
    }

    /// <summary>Centra un texto horizontalmente a una altura relativa de la pantalla.</summary>
    private static void Colocar(RectTransform rt, float alturaRelativa, float ancho, float alto)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, alturaRelativa);
        rt.sizeDelta = new Vector2(ancho, alto);
        rt.anchoredPosition = Vector2.zero;
    }

    // ------------------------------------------------------------------ Eventos

    private void OnEnable()
    {
        SceneManager.sceneLoaded += AlCargarEscena;
        GameEvents.OnJugadorEliminado += AlEliminarJugador;
        GameEvents.OnPruebaSuperada += AlSuperarPrueba;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        GameEvents.OnJugadorEliminado -= AlEliminarJugador;
        GameEvents.OnPruebaSuperada -= AlSuperarPrueba;
    }

    private void AlEliminarJugador(string fuente)
    {
        MostrarResultado("ELIMINADO", $"por {fuente.ToLowerInvariant()}", ConfigInterfaz.Actual.colorAcento);
    }

    private void AlSuperarPrueba(string prueba)
    {
        MostrarResultado("PRUEBA SUPERADA", prueba, ConfigInterfaz.Actual.colorVictoria);
    }

    // ------------------------------------------------------------------ Cambio de escena con fundido

    /// <summary>Carga una escena con fundido a negro. Úsalo en lugar de SceneManager.LoadScene.</summary>
    public static void CargarEscena(string nombre)
    {
        // Una sesión activa cambia sus escenas compartidas únicamente mediante NGO.
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled &&
            FourDie.Multiplayer.CoopSessionMenu.Instance.HasSession)
        {
            Debug.LogWarning("[4Die] Sal de la sesión antes de realizar una carga local de escena.");
            return;
        }
        if (Instancia == null)
        {
            SceneManager.LoadScene(nombre);
            return;
        }
        if (Instancia.EnTransicion) return;
        Instancia.StartCoroutine(Instancia.Transicion(nombre));
    }

    private IEnumerator Transicion(string nombre)
    {
        EnTransicion = true;
        Pausa.CerrarSinReanudar();
        Opciones.Cerrar();

        yield return Fundir(fundido, 1f, duracionFundido);

        Time.timeScale = 1f;
        AudioListener.pause = false;
        OcultarResultado();

        AsyncOperation carga = SceneManager.LoadSceneAsync(nombre);
        while (carga != null && !carga.isDone) yield return null;

        EnTransicion = false;
        // El fundido de entrada lo hace AlCargarEscena
    }

    private void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        UIFabrica.AsegurarEventSystem();
        OcultarResultado();

        // En las escenas sin control de cámara (menú, lobby, ruleta...) el cursor debe verse siempre.
        // Así nunca se queda bloqueado al volver de una escena que lo había ocultado.
        if (FindAnyObjectByType<ControlCursorJuego>() == null)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        StartCoroutine(Entrar(escena.name));
    }

    private IEnumerator Entrar(string nombre)
    {
        if (!FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled && Presentaciones.TryGetValue(nombre, out Presentacion p))
        {
            // Tiempo detenido mientras se lee el título: el cronómetro del nivel no corre
            MostrandoPresentacion = true;
            Time.timeScale = 0f;

            txtAntetitulo.text = p.antetitulo;
            txtTitulo.text = p.titulo;
            txtDescripcion.text = p.descripcion;
            grupoPresentacion.alpha = 1f;

            yield return Fundir(fundido, 0f, duracionFundido);
            yield return new WaitForSecondsRealtime(duracionPresentacion);
            yield return Fundir(grupoPresentacion, 0f, duracionFundido);

            Time.timeScale = 1f;
            MostrandoPresentacion = false;
        }
        else
        {
            grupoPresentacion.alpha = 0f;
            grupoPresentacion.blocksRaycasts = false;
            yield return Fundir(fundido, 0f, duracionFundido);
        }
    }

    // ------------------------------------------------------------------ Resultado

    private void MostrarResultado(string titulo, string detalle, Color color)
    {
        txtResultado.text = titulo;
        txtResultado.color = color;
        txtResultadoDetalle.text = detalle;
        MostrandoResultado = true;
        Pausa.CerrarSinReanudar();

        if (rutinaResultado != null) StopCoroutine(rutinaResultado);
        rutinaResultado = StartCoroutine(Fundir(grupoResultado, 1f, 0.5f));
    }

    private void OcultarResultado()
    {
        if (rutinaResultado != null) StopCoroutine(rutinaResultado);
        rutinaResultado = null;
        grupoResultado.alpha = 0f;
        // Invisible no basta: si sigue bloqueando los clics, los botones de la escena siguiente no responden
        grupoResultado.blocksRaycasts = false;
        MostrandoResultado = false;
    }

    // ------------------------------------------------------------------ Utilidades

    private static IEnumerator Fundir(CanvasGroup grupo, float destino, float duracion)
    {
        float inicio = grupo.alpha;
        grupo.blocksRaycasts = true;
        for (float t = 0f; t < duracion; t += Time.unscaledDeltaTime)
        {
            grupo.alpha = Mathf.Lerp(inicio, destino, t / duracion);
            yield return null;
        }
        grupo.alpha = destino;
        grupo.blocksRaycasts = destino > 0.01f;
    }
}
