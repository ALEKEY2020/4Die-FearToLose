using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Panel de opciones (volumen, sensibilidad del ratón, pantalla completa).
/// Se abre desde el botón OPCIONES del menú principal o desde el menú de pausa.
/// Los valores se guardan al momento en <see cref="OpcionesJuego"/>.
/// </summary>
public class PanelOpciones : MonoBehaviour
{
    public bool Abierto { get; private set; }
    /// <summary>Frame en que se cerró; evita que la misma tecla Esc cierre también la pausa.</summary>
    public int FrameCerrado { get; private set; } = -1;

    private GameObject raiz;
    private Slider sliderVolumen;
    private Slider sliderSensibilidad;
    private Toggle togglePantallaCompleta;
    private Action alCerrar;

    public void Construir(Transform padre)
    {
        // Fondo oscuro a pantalla completa que bloquea los clics al juego
        Image velo = UIFabrica.CrearImagen("Opciones", padre, new Color(0f, 0f, 0f, 0.6f), completa: true);
        raiz = velo.gameObject;

        RectTransform panel = UIFabrica.CrearPanelVertical("Panel", raiz.transform, new Vector2(760f, 560f));
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;

        var titulo = UIFabrica.CrearTexto("Titulo", panel, "OPCIONES", 80f, true, ConfigInterfaz.Actual.colorAcento);
        UIFabrica.AsignarAlto(titulo.gameObject, 110f);

        sliderVolumen = UIFabrica.CrearSlider("Volumen", panel, 0f, 1f, OpcionesJuego.Volumen,
            v => OpcionesJuego.Volumen = v);
        sliderSensibilidad = UIFabrica.CrearSlider("Sensibilidad", panel,
            OpcionesJuego.SensibilidadMinima, OpcionesJuego.SensibilidadMaxima, OpcionesJuego.Sensibilidad,
            v => OpcionesJuego.Sensibilidad = v);
        togglePantallaCompleta = UIFabrica.CrearToggle("Pantalla completa", panel, OpcionesJuego.PantallaCompleta,
            v => OpcionesJuego.PantallaCompleta = v);

        UIFabrica.CrearBoton("BtnVolver", panel, "VOLVER", Cerrar);

        raiz.SetActive(false);
    }

    /// <param name="alCerrarPanel">Qué hacer al cerrar (p. ej. volver a mostrar la pausa).</param>
    public void Abrir(Action alCerrarPanel = null)
    {
        alCerrar = alCerrarPanel;
        UIFabrica.AsegurarEventSystem();

        // Refrescar por si cambiaron desde otro sitio
        sliderVolumen.SetValueWithoutNotify(OpcionesJuego.Volumen);
        sliderSensibilidad.SetValueWithoutNotify(OpcionesJuego.Sensibilidad);
        togglePantallaCompleta.SetIsOnWithoutNotify(OpcionesJuego.PantallaCompleta);

        raiz.SetActive(true);
        Abierto = true;
    }

    public void Cerrar()
    {
        if (!Abierto) return;
        raiz.SetActive(false);
        Abierto = false;
        FrameCerrado = Time.frameCount;

        Action callback = alCerrar;
        alCerrar = null;
        callback?.Invoke();
    }

    private void Update()
    {
        if (Abierto && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Cerrar();
    }
}
