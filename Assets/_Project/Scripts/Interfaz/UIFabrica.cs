using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Crea por código los elementos de interfaz con el estilo de <see cref="ConfigInterfaz"/>.
/// Así la pausa, las opciones y los fundidos no dependen de prefabs ni de escenas concretas.
/// </summary>
public static class UIFabrica
{
    private static ConfigInterfaz Config => ConfigInterfaz.Actual;

    public static bool EscribiendoTexto => EventSystem.current != null &&
        EventSystem.current.currentSelectedGameObject != null &&
        EventSystem.current.currentSelectedGameObject.GetComponentInParent<TMP_InputField>() is TMP_InputField field && field.isFocused;

    /// <summary>Entrada TMP con las mismas fuentes del resto de la interfaz.</summary>
    public static TMP_InputField CrearEntrada(string nombre, Transform padre, string placeholder)
    {
        Image fondo = CrearImagen(nombre, padre, new Color(0.26f, 0.26f, 0.3f, 1f));
        AsignarAlto(fondo.gameObject, 54f);
        Outline borde = fondo.gameObject.AddComponent<Outline>(); // Que se distinga de los botones
        borde.effectColor = Config.colorAcento;
        borde.effectDistance = new Vector2(2f, 2f);
        RectTransform viewport = CrearPantallaCompleta("Viewport", fondo.transform);
        viewport.offsetMin = new Vector2(12f, 4f);
        viewport.offsetMax = new Vector2(-12f, -4f);
        viewport.gameObject.AddComponent<RectMask2D>();
        TextMeshProUGUI texto = CrearTexto("Texto", viewport, "", 26f);
        texto.alignment = TextAlignmentOptions.MidlineLeft;
        texto.textWrappingMode = TextWrappingModes.NoWrap;
        texto.rectTransform.anchorMin = Vector2.zero;
        texto.rectTransform.anchorMax = Vector2.one;
        texto.rectTransform.offsetMin = texto.rectTransform.offsetMax = Vector2.zero;
        TextMeshProUGUI pista = CrearTexto("Placeholder", viewport, placeholder, 24f, false, new Color(0.82f, 0.82f, 0.85f));
        pista.rectTransform.anchorMin = Vector2.zero;
        pista.rectTransform.anchorMax = Vector2.one;
        pista.rectTransform.offsetMin = pista.rectTransform.offsetMax = Vector2.zero;
        TMP_InputField campo = fondo.gameObject.AddComponent<TMP_InputField>();
        campo.targetGraphic = fondo;
        campo.textViewport = viewport;
        campo.textComponent = texto;
        campo.placeholder = pista;
        campo.characterLimit = 16;
        campo.lineType = TMP_InputField.LineType.SingleLine;
        campo.richText = false;
        return campo;
    }

    public static RectTransform CrearRect(string nombre, Transform padre)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        return (RectTransform)go.transform;
    }

    /// <summary>Rect que ocupa toda la pantalla (o todo su padre).</summary>
    public static RectTransform CrearPantallaCompleta(string nombre, Transform padre)
    {
        RectTransform rt = CrearRect(nombre, padre);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static Image CrearImagen(string nombre, Transform padre, Color color, bool completa = false)
    {
        RectTransform rt = completa ? CrearPantallaCompleta(nombre, padre) : CrearRect(nombre, padre);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        return img;
    }

    public static TextMeshProUGUI CrearTexto(string nombre, Transform padre, string texto, float tamano,
                                             bool titulo = false, Color? color = null)
    {
        RectTransform rt = CrearRect(nombre, padre);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.font = titulo ? Config.FuenteTitulos : Config.FuenteTexto;
        tmp.text = texto;
        tmp.fontSize = tamano;
        tmp.color = color ?? Config.colorTexto;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    /// <summary>Panel vertical con fondo oscuro y separación automática entre hijos.</summary>
    public static RectTransform CrearPanelVertical(string nombre, Transform padre, Vector2 tamano, float espacio = 18f)
    {
        Image fondo = CrearImagen(nombre, padre, Config.colorPanel);
        RectTransform rt = fondo.rectTransform;
        rt.sizeDelta = tamano;

        VerticalLayoutGroup layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 36, 36);
        layout.spacing = espacio;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return rt;
    }

    public static Button CrearBoton(string nombre, Transform padre, string texto, UnityAction alPulsar, float alto = 64f)
    {
        Image img = CrearImagen(nombre, padre, Config.colorBoton);
        img.rectTransform.sizeDelta = new Vector2(360f, alto);

        Button boton = img.gameObject.AddComponent<Button>();
        ColorBlock colores = boton.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(1f, 1f, 1f, 1f);
        colores.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colores.selectedColor = Color.white;
        boton.colors = colores;
        if (alPulsar != null) boton.onClick.AddListener(alPulsar);

        // Efecto de hover rojo (mismo estilo que los botones del menú)
        BotonHoverInterfaz hover = img.gameObject.AddComponent<BotonHoverInterfaz>();
        hover.Configurar(img, Config.colorBoton, Config.colorBotonHover);

        TextMeshProUGUI tmp = CrearTexto("Texto", img.transform, texto, 36f);
        RectTransform rtTexto = tmp.rectTransform;
        rtTexto.anchorMin = Vector2.zero;
        rtTexto.anchorMax = Vector2.one;
        rtTexto.offsetMin = Vector2.zero;
        rtTexto.offsetMax = Vector2.zero;

        AsignarAlto(img.gameObject, alto);
        return boton;
    }

    /// <summary>Fila "etiqueta + slider" para el panel de opciones.</summary>
    public static Slider CrearSlider(string etiqueta, Transform padre, float min, float max, float valor,
                                     UnityAction<float> alCambiar)
    {
        RectTransform fila = CrearRect("Fila_" + etiqueta, padre);
        AsignarAlto(fila.gameObject, 70f);

        TextMeshProUGUI tmp = CrearTexto("Etiqueta", fila, etiqueta, 30f);
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.rectTransform.anchorMin = new Vector2(0f, 0f);
        tmp.rectTransform.anchorMax = new Vector2(0.45f, 1f);
        tmp.rectTransform.offsetMin = Vector2.zero;
        tmp.rectTransform.offsetMax = Vector2.zero;

        GameObject goSlider = DefaultControls.CreateSlider(new DefaultControls.Resources());
        goSlider.name = "Slider";
        goSlider.transform.SetParent(fila, false);
        RectTransform rtSlider = (RectTransform)goSlider.transform;
        rtSlider.anchorMin = new Vector2(0.5f, 0.3f);
        rtSlider.anchorMax = new Vector2(1f, 0.7f);
        rtSlider.offsetMin = Vector2.zero;
        rtSlider.offsetMax = Vector2.zero;

        // Colores del slider por defecto adaptados al estilo
        foreach (Image img in goSlider.GetComponentsInChildren<Image>())
        {
            if (img.name == "Background") img.color = new Color(0.2f, 0.2f, 0.2f, 1f);
            else if (img.name == "Fill") img.color = Config.colorAcento;
            else if (img.name == "Handle") img.color = Config.colorTexto;
        }

        Slider slider = goSlider.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(valor);
        if (alCambiar != null) slider.onValueChanged.AddListener(alCambiar);
        return slider;
    }

    /// <summary>Fila "etiqueta + casilla" para el panel de opciones.</summary>
    public static Toggle CrearToggle(string etiqueta, Transform padre, bool valor, UnityAction<bool> alCambiar)
    {
        RectTransform fila = CrearRect("Fila_" + etiqueta, padre);
        AsignarAlto(fila.gameObject, 60f);

        TextMeshProUGUI tmp = CrearTexto("Etiqueta", fila, etiqueta, 30f);
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.rectTransform.anchorMin = new Vector2(0f, 0f);
        tmp.rectTransform.anchorMax = new Vector2(0.8f, 1f);
        tmp.rectTransform.offsetMin = Vector2.zero;
        tmp.rectTransform.offsetMax = Vector2.zero;

        GameObject goToggle = DefaultControls.CreateToggle(new DefaultControls.Resources());
        goToggle.name = "Toggle";
        goToggle.transform.SetParent(fila, false);

        // La plantilla por defecto trae una etiqueta de texto antigua que no usamos
        Text etiquetaVieja = goToggle.GetComponentInChildren<Text>();
        if (etiquetaVieja != null) Object.Destroy(etiquetaVieja.gameObject);

        RectTransform rtToggle = (RectTransform)goToggle.transform;
        rtToggle.anchorMin = new Vector2(1f, 0.5f);
        rtToggle.anchorMax = new Vector2(1f, 0.5f);
        rtToggle.pivot = new Vector2(1f, 0.5f);
        rtToggle.anchoredPosition = Vector2.zero;
        rtToggle.sizeDelta = new Vector2(36f, 36f);

        foreach (Image img in goToggle.GetComponentsInChildren<Image>())
        {
            RectTransform r = img.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = img.name == "Checkmark" ? new Vector2(6f, 6f) : Vector2.zero;
            r.offsetMax = img.name == "Checkmark" ? new Vector2(-6f, -6f) : Vector2.zero;
            img.color = img.name == "Checkmark" ? Config.colorAcento : new Color(0.2f, 0.2f, 0.2f, 1f);
        }

        Toggle toggle = goToggle.GetComponent<Toggle>();
        toggle.SetIsOnWithoutNotify(valor);
        if (alCambiar != null) toggle.onValueChanged.AddListener(alCambiar);
        return toggle;
    }

    public static void AsignarAlto(GameObject go, float alto)
    {
        LayoutElement le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredHeight = alto;
        le.minHeight = alto;
    }

    /// <summary>Los botones necesitan un EventSystem en la escena; si falta (p. ej. en Nivel3_3D) se crea uno.</summary>
    public static void AsegurarEventSystem()
    {
        if (EventSystem.current != null || Object.FindAnyObjectByType<EventSystem>() != null) return;
        GameObject go = new GameObject("EventSystem (4Die)");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
    }
}
