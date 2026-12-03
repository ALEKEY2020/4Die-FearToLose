using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FourDie.Multiplayer;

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
    private CoopSessionMenu online;
    private TMP_InputField campoCodigo;
    private TextMeshProUGUI txtSala, txtConexion, txtCodigo, txtContador, txtResumenListos;
    private TextMeshProUGUI txtPersonajeLocal, txtRequisitoInicio, txtBotonListo, txtBotonCopiar, txtBotonInicio;
    private GameObject formularioConexion, invitacion;
    private CanvasGroup grupoInicioOnline;
    private Button btnCrearSala, btnUnirse, btnListo, btnCopiar;
    private readonly Button[] botonesPersonaje = new Button[3];
    private readonly Outline[] bordesPersonaje = new Outline[3];
    private readonly TarjetaLobby[] tarjetas = new TarjetaLobby[CoopLobbyState.MaxPlayers];
    private float copiadoHasta;

    private sealed class TarjetaLobby
    {
        public Image fondo, franjaLocal, insigniaEstado;
        public TextMeshProUGUI nombre, rol, personaje, estado;
    }

    private void Start()
    {
        selector = GetComponent<LobbyCharacterSelector>();
        puente = FindAnyObjectByType<LobbyLocalBridge>();

        OcultarBotonAntiguo();
        Construir();

        if (CoopSessionMenu.OnlineLobbyEnabled)
        {
            online = CoopSessionMenu.Instance;
            ConstruirOnline();
            online.Changed += ActualizarOnline;
            ActualizarOnline();
        }

        if (selector != null)
        {
            selector.OnSeleccionCambiada += MostrarExpediente;
            MostrarExpediente(selector.IndiceActual);
        }
    }

    private void OnDestroy()
    {
        if (online != null) online.Changed -= ActualizarOnline;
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
        // En online mantener espacio para ambos paneles también en pantallas 4:3 o ultrapanorámicas.
        if (CoopSessionMenu.OnlineLobbyEnabled) escalador.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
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
            CoopSessionMenu.OnlineLobbyEnabled
                ? "A / D o clic para elegir · Cambiar personaje desmarca Listo"
                : "A / D  o  clic para elegir      ·      Enter para comenzar", 22f, false, new Color(0.6f, 0.6f, 0.6f));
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

    private void ConstruirOnline()
    {
        // Paneles laterales: conservan libre el expediente central y los modelos de la escena.
        RectTransform panel = CrearPanelOnline("PanelConexionOnline", false, 716f);
        TextoOnline("TituloOnline", panel, "COOPERATIVO ONLINE", 30f, 42f, true);
        txtSala = TextoOnline("Sala", panel, "", 21f, 36f);

        RectTransform formulario = BloqueVertical("FormularioConexion", panel, 178f, 8f);
        formularioConexion = formulario.gameObject;
        btnCrearSala = BotonOnline("CrearSala", formulario, "CREAR SALA", () => { _ = online.CreateAsync(); }, 54f);
        campoCodigo = UIFabrica.CrearEntrada("CodigoInvitacion", formulario, "Escribe aquí el código");
        btnUnirse = BotonOnline("Unirse", formulario, "UNIRSE CON CÓDIGO", UnirseConCodigo, 54f);

        RectTransform compartir = BloqueVertical("InvitacionSala", panel, 150f, 8f);
        invitacion = compartir.gameObject;
        TextoOnline("EtiquetaCodigo", compartir, "CÓDIGO DE LA SALA", 20f, 22f);
        txtCodigo = TextoOnline("CodigoSala", compartir, "", 46f, 56f);
        txtCodigo.characterSpacing = 5f;
        txtCodigo.textWrappingMode = TextWrappingModes.NoWrap;
        txtCodigo.enableAutoSizing = true;
        txtCodigo.fontSizeMin = 24f;
        txtCodigo.fontSizeMax = 46f;
        btnCopiar = BotonOnline("CopiarCodigo", compartir, "COPIAR CÓDIGO", CopiarCodigo, 48f);
        txtBotonCopiar = btnCopiar.GetComponentInChildren<TextMeshProUGUI>();

        TextoOnline("EtiquetaPersonaje", panel, "TU PERSONAJE", 22f, 24f);
        RectTransform opciones = UIFabrica.CrearRect("SelectorPersonajeOnline", panel);
        UIFabrica.AsignarAlto(opciones.gameObject, 50f);
        var horizontal = opciones.gameObject.AddComponent<HorizontalLayoutGroup>();
        horizontal.spacing = 8f;
        horizontal.childControlWidth = horizontal.childControlHeight = true;
        horizontal.childForceExpandWidth = true;
        horizontal.childForceExpandHeight = false;
        for (int i = 0; i < botonesPersonaje.Length; i++)
        {
            int indice = i;
            botonesPersonaje[i] = BotonOnline("Personaje_" + i, opciones,
                LobbyCharacterSelector.Nombres[i].Split(' ')[0], () => ElegirPersonajeOnline(indice), 50f);
            var layout = botonesPersonaje[i].GetComponent<LayoutElement>();
            layout.minWidth = 0f;
            layout.preferredWidth = 100f;
            layout.flexibleWidth = 1f;
            botonesPersonaje[i].GetComponentInChildren<TextMeshProUGUI>().fontSize = 20f;
            bordesPersonaje[i] = botonesPersonaje[i].gameObject.AddComponent<Outline>();
            bordesPersonaje[i].effectColor = ConfigInterfaz.Actual.colorAcento;
            bordesPersonaje[i].effectDistance = new Vector2(2f, 2f);
        }
        txtPersonajeLocal = TextoOnline("PersonajeLocal", panel, "", 22f, 54f);
        txtConexion = TextoOnline("EstadoConexion", panel, "", 20f, 100f);
        txtConexion.enableAutoSizing = true;
        txtConexion.fontSizeMin = 16f;
        txtConexion.fontSizeMax = 20f;

        RectTransform roster = CrearPanelOnline("RosterOnline", true, 744f);
        txtContador = TextoOnline("ContadorJugadores", roster, "", 30f, 40f, true);
        txtResumenListos = TextoOnline("ResumenListos", roster, "", 22f, 44f);
        RectTransform filas = BloqueVertical("TarjetasJugadores", roster, 400f, 8f);
        // Cuatro tarjetas reutilizables; las plazas vacías se limpian al salir un participante.
        for (int i = 0; i < tarjetas.Length; i++) tarjetas[i] = CrearTarjeta(filas, i);
        btnListo = BotonOnline("Listo", roster, "MARCAR LISTO", online.ToggleReady, 56f);
        txtBotonListo = btnListo.GetComponentInChildren<TextMeshProUGUI>();
        txtRequisitoInicio = TextoOnline("RequisitoInicio", roster, "", 20f, 64f);
        txtBotonInicio = btnComenzar.GetComponentInChildren<TextMeshProUGUI>();
        grupoInicioOnline = btnComenzar.gameObject.AddComponent<CanvasGroup>();
    }

    private RectTransform CrearPanelOnline(string nombre, bool derecha, float alto)
    {
        RectTransform panel = UIFabrica.CrearPanelVertical(nombre, btnVolver.transform.parent,
            new Vector2(400f, alto), 12f);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(derecha ? 1f : 0f, 1f);
        panel.anchoredPosition = new Vector2(derecha ? -24f : 24f, -150f);
        var layout = panel.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 24, 20);
        layout.childControlHeight = true; // Respetar los altos definidos con LayoutElement.
        return panel;
    }

    private static RectTransform BloqueVertical(string nombre, Transform padre, float alto, float espacio)
    {
        RectTransform bloque = UIFabrica.CrearRect(nombre, padre);
        UIFabrica.AsignarAlto(bloque.gameObject, alto);
        var layout = bloque.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = espacio;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return bloque;
    }

    private static TextMeshProUGUI TextoOnline(string nombre, Transform padre, string texto, float tamano, float alto, bool titulo = false)
    {
        var etiqueta = UIFabrica.CrearTexto(nombre, padre, texto, tamano, titulo);
        etiqueta.overflowMode = TextOverflowModes.Ellipsis;
        UIFabrica.AsignarAlto(etiqueta.gameObject, alto);
        return etiqueta;
    }

    private static Button BotonOnline(string nombre, Transform padre, string texto, UnityEngine.Events.UnityAction accion, float alto)
    {
        Button boton = UIFabrica.CrearBoton(nombre, padre, texto, accion, alto);
        var etiqueta = boton.GetComponentInChildren<TextMeshProUGUI>();
        etiqueta.fontSize = 24f;
        etiqueta.textWrappingMode = TextWrappingModes.NoWrap;
        return boton;
    }

    private static TextMeshProUGUI TextoTarjeta(string nombre, Transform padre, float tamano,
        Vector2 ancla, Vector2 posicion, Vector2 dimensiones)
    {
        var texto = UIFabrica.CrearTexto(nombre, padre, "", tamano);
        var rect = texto.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = ancla;
        rect.anchoredPosition = posicion;
        rect.sizeDelta = dimensiones;
        texto.alignment = ancla.x == 0f ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight;
        texto.textWrappingMode = TextWrappingModes.NoWrap;
        texto.overflowMode = TextOverflowModes.Ellipsis;
        return texto;
    }

    private static TarjetaLobby CrearTarjeta(Transform padre, int indice)
    {
        var tarjeta = new TarjetaLobby();
        tarjeta.fondo = UIFabrica.CrearImagen("Jugador_" + (indice + 1), padre, ConfigInterfaz.Actual.colorPanel);
        UIFabrica.AsignarAlto(tarjeta.fondo.gameObject, 94f);
        tarjeta.franjaLocal = UIFabrica.CrearImagen("IndicadorLocal", tarjeta.fondo.transform, ConfigInterfaz.Actual.colorAcento);
        var franja = tarjeta.franjaLocal.rectTransform;
        franja.anchorMin = Vector2.zero;
        franja.anchorMax = new Vector2(0f, 1f);
        franja.pivot = new Vector2(0f, 0.5f);
        franja.sizeDelta = new Vector2(4f, 0f);
        franja.anchoredPosition = Vector2.zero;
        tarjeta.nombre = TextoTarjeta("NombreJugador", tarjeta.fondo.transform, 22f,
            new Vector2(0f, 1f), new Vector2(14f, -8f), new Vector2(230f, 30f));
        tarjeta.nombre.fontStyle = FontStyles.Bold;
        tarjeta.rol = TextoTarjeta("RolHost", tarjeta.fondo.transform, 18f,
            Vector2.one, new Vector2(-14f, -10f), new Vector2(82f, 26f));
        tarjeta.rol.color = new Color(1f, 0.8f, 0.35f);
        tarjeta.personaje = TextoTarjeta("Personaje", tarjeta.fondo.transform, 22f,
            Vector2.zero, new Vector2(14f, 13f), new Vector2(190f, 30f));
        tarjeta.insigniaEstado = UIFabrica.CrearImagen("InsigniaEstado", tarjeta.fondo.transform, Color.gray);
        var insignia = tarjeta.insigniaEstado.rectTransform;
        insignia.anchorMin = insignia.anchorMax = insignia.pivot = new Vector2(1f, 0f);
        insignia.anchoredPosition = new Vector2(-12f, 12f);
        insignia.sizeDelta = new Vector2(118f, 30f);
        tarjeta.estado = UIFabrica.CrearTexto("EstadoListo", insignia, "", 18f);
        tarjeta.estado.rectTransform.anchorMin = Vector2.zero;
        tarjeta.estado.rectTransform.anchorMax = Vector2.one;
        tarjeta.estado.rectTransform.offsetMin = tarjeta.estado.rectTransform.offsetMax = Vector2.zero;
        return tarjeta;
    }

    private void ElegirPersonajeOnline(int indice)
    {
        if (online == null || online.Busy || online.Starting) return;
        if (selector != null) selector.SeleccionarPorIndice(indice);
        else online.SelectCharacter(indice);
    }

    private void UnirseConCodigo()
    {
        // Sin código no se puede entrar: llevar al jugador al campo donde se escribe
        if (string.IsNullOrWhiteSpace(campoCodigo.text)) campoCodigo.ActivateInputField();
        _ = online.JoinAsync(campoCodigo.text);
    }

    private void CopiarCodigo()
    {
        if (online == null || string.IsNullOrEmpty(online.Code)) return;
        GUIUtility.systemCopyBuffer = online.Code;
        copiadoHasta = Time.unscaledTime + 2f;
        txtBotonCopiar.text = "CÓDIGO COPIADO";
    }

    private static void ActualizarTarjeta(TarjetaLobby tarjeta, int indice, CoopLobbyState.Participant? participante, ulong localId)
    {
        bool ocupada = participante.HasValue;
        bool local = ocupada && participante.Value.ClientId == localId;
        bool listo = ocupada && participante.Value.Ready;
        tarjeta.franjaLocal.gameObject.SetActive(local);
        tarjeta.fondo.color = local ? new Color(0.11f, 0.17f, 0.21f, 0.98f)
            : ocupada ? new Color(0.09f, 0.09f, 0.11f, 0.98f) : new Color(0.06f, 0.06f, 0.07f, 0.75f);
        tarjeta.nombre.text = ocupada ? $"JUGADOR {indice + 1}{(local ? " · TÚ" : "")}" : $"PLAZA {indice + 1}";
        tarjeta.nombre.color = ocupada ? ConfigInterfaz.Actual.colorTexto : Color.gray;
        tarjeta.rol.text = ocupada && participante.Value.ClientId == Unity.Netcode.NetworkManager.ServerClientId ? "HOST" : "";
        tarjeta.personaje.text = ocupada ? LobbyCharacterSelector.Nombres[participante.Value.CharacterIndex] : "Esperando jugador";
        tarjeta.personaje.color = ocupada ? ConfigInterfaz.Actual.colorTexto : Color.gray;
        tarjeta.estado.text = !ocupada ? "LIBRE" : listo ? "LISTO" : "NO LISTO";
        tarjeta.estado.color = listo ? ConfigInterfaz.Actual.colorVictoria : ocupada ? new Color(1f, 0.83f, 0.5f) : Color.gray;
        tarjeta.insigniaEstado.color = listo ? new Color(0.06f, 0.27f, 0.16f)
            : ocupada ? new Color(0.24f, 0.17f, 0.08f) : new Color(0.12f, 0.12f, 0.13f);
    }

    private string RequisitoInicio(int cantidad, int listos)
    {
        if (online.Starting) return "Cargando el nivel para todos...";
        if (online.Busy) return "Esperando a que termine la conexión...";
        if (!online.HasSession) return "Crea una sala o únete con un código.";
        if (cantidad < CoopLobbyState.MinPlayers) return "Se necesitan al menos 2 jugadores para iniciar.";
        if (listos < cantidad) return cantidad - listos == 1
            ? "Falta 1 jugador por marcar Listo." : $"Faltan {cantidad - listos} jugadores por marcar Listo.";
        if (!online.IsHost) return "Todos listos. El host puede iniciar la partida.";
        return online.CanStart ? "Todos listos. Puedes iniciar la partida." : "Esperando la sincronización de jugadores...";
    }

    private void ActualizarOnline()
    {
        if (online == null || txtSala == null) return;
        bool conectados = online.HasSession;
        var participantes = online.Participants;
        int cantidad = participantes.Length;
        int listos = 0;
        CoopLobbyState.Participant? jugadorLocal = null;
        foreach (var jugador in participantes)
        {
            if (jugador.Ready) listos++;
            if (jugador.ClientId == online.LocalClientId) jugadorLocal = jugador;
        }

        formularioConexion.SetActive(!conectados);
        invitacion.SetActive(conectados);
        campoCodigo.interactable = !online.Busy;
        txtSala.text = !conectados ? "CREA UNA SALA O ÚNETE" : online.IsHost ? "HOST · SALA PRIVADA" : "CONECTADO A LA SALA";
        if (txtCodigo.text != online.Code) copiadoHasta = 0f;
        txtCodigo.text = online.Code;
        btnCopiar.interactable = conectados && !string.IsNullOrEmpty(online.Code);
        txtBotonCopiar.text = Time.unscaledTime < copiadoHasta ? "CÓDIGO COPIADO" : "COPIAR CÓDIGO";
        btnCrearSala.interactable = btnUnirse.interactable = !online.Busy;
        txtContador.text = $"JUGADORES · {cantidad}/{CoopLobbyState.MaxPlayers}";
        txtResumenListos.text = !conectados ? "Hasta 4 jugadores cooperando"
            : cantidad == 0 ? "Sincronizando participantes..." : $"{listos}/{cantidad} LISTOS";
        for (int i = 0; i < tarjetas.Length; i++)
            ActualizarTarjeta(tarjetas[i], i, i < cantidad ? participantes[i] : (CoopLobbyState.Participant?)null, online.LocalClientId);

        for (int i = 0; i < botonesPersonaje.Length; i++)
        {
            botonesPersonaje[i].interactable = !online.Busy && !online.Starting;
            bordesPersonaje[i].enabled = online.SelectedCharacter == i;
        }
        bool confirmando = conectados && (!jugadorLocal.HasValue || jugadorLocal.Value.CharacterIndex != online.SelectedCharacter);
        txtPersonajeLocal.text = $"{LobbyCharacterSelector.Nombres[online.SelectedCharacter]}\n"
            + (confirmando ? "Confirmando selección..." : "Cambiar personaje desmarca Listo.");
        btnListo.gameObject.SetActive(conectados);
        btnListo.interactable = conectados && jugadorLocal.HasValue && !confirmando && !online.Busy && !online.Starting;
        txtBotonListo.text = online.LocalReady ? "CANCELAR LISTO" : "MARCAR LISTO";
        txtBotonListo.color = online.LocalReady ? ConfigInterfaz.Actual.colorVictoria : ConfigInterfaz.Actual.colorTexto;
        btnComenzar.interactable = online.CanStart;
        grupoInicioOnline.alpha = online.CanStart ? 1f : 0.45f;
        grupoInicioOnline.interactable = online.CanStart;
        txtBotonInicio.text = online.Starting ? "CARGANDO..." : "INICIAR PARTIDA";
        txtRequisitoInicio.text = RequisitoInicio(cantidad, listos);
        btnVolver.interactable = !online.Busy;
        txtConexion.text = online.Starting ? "Preparando el nivel para todos..." : online.Status;
    }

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
        if (online != null && copiadoHasta > 0f && Time.unscaledTime >= copiadoHasta)
        {
            copiadoHasta = 0f;
            txtBotonCopiar.text = "COPIAR CÓDIGO";
        }
        Keyboard teclado = Keyboard.current;
        if (teclado == null || saliendo || UIFabrica.EscribiendoTexto) return;
        if (teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame) Comenzar();
        else if (teclado.escapeKey.wasPressedThisFrame) Volver();
    }

    private void Comenzar()
    {
        if (saliendo) return;
        if (online != null)
        {
            if (online.CanStart) _ = online.StartGameAsync();
            return;
        }
        saliendo = true;
        if (puente != null) puente.IniciarPartidaLocal();
        else GameEvents.SolicitarCambioEscena("Nivel3_3D");
    }

    private void Volver()
    {
        if (saliendo) return;
        if (online != null)
        {
            if (!online.Busy) _ = online.ExitToMenuAsync();
            return;
        }
        saliendo = true;
        if (puente != null) puente.VolverAlMenu();
        else GameEvents.SolicitarCambioEscena("MenuScene");
    }
}
