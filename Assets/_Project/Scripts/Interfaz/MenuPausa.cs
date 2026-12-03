using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Menú de pausa con Esc en las escenas jugables: detiene el tiempo y el audio.
/// Opciones: Continuar, Opciones y Salir al menú (la partida se guarda al salir del nivel).
///
/// Lee Esc en LateUpdate, después de ControlCursorJuego (que libera el cursor con Esc en su Update),
/// para poder volver a bloquear el cursor al reanudar en el mismo frame.
/// </summary>
public class MenuPausa : MonoBehaviour
{
    [Tooltip("Escenas en las que Esc abre la pausa.")]
    public string[] escenasConPausa = { "Nivel3_3D", "Nivel3_Laberinto_Proto", "RuletaCastigo_Proto", "RuletaCastigo_3D", "Nivel5_Condena_Proto" };

    public bool Abierto { get; private set; }

    private GameObject raiz;
    private InterfazGlobal interfaz;

    public void Construir(Transform padre, InterfazGlobal duenio)
    {
        interfaz = duenio;

        Image velo = UIFabrica.CrearImagen("Pausa", padre, new Color(0f, 0f, 0f, 0.6f), completa: true);
        raiz = velo.gameObject;

        RectTransform panel = UIFabrica.CrearPanelVertical("Panel", raiz.transform, new Vector2(520f, 520f), 22f);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;

        var titulo = UIFabrica.CrearTexto("Titulo", panel, "PAUSA", 90f, true, ConfigInterfaz.Actual.colorAcento);
        UIFabrica.AsignarAlto(titulo.gameObject, 120f);

        UIFabrica.CrearBoton("BtnContinuar", panel, "CONTINUAR", Reanudar);
        UIFabrica.CrearBoton("BtnOpciones", panel, "OPCIONES", AbrirOpciones);
        UIFabrica.CrearBoton("BtnSalirMenu", panel, "SALIR AL MENÚ", SalirAlMenu);

        raiz.SetActive(false);
    }

    private void LateUpdate()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        // Esc ya lo usó el panel de opciones este frame (para cerrarse)
        if (interfaz.Opciones.Abierto || interfaz.Opciones.FrameCerrado == Time.frameCount) return;

        if (Abierto) Reanudar();
        else if (PuedePausar()) Pausar();
    }

    private bool PuedePausar()
    {
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled) return false;
        if (interfaz.Ocupada) return false;
        string escena = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        return Array.IndexOf(escenasConPausa, escena) >= 0;
    }

    public void Pausar()
    {
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled) return;
        UIFabrica.AsegurarEventSystem();
        raiz.SetActive(true);
        Abierto = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Reanudar()
    {
        if (!Abierto) return;
        CerrarSinReanudar();
        Time.timeScale = 1f;
        AudioListener.pause = false;

        // En el laberinto 3D el cursor vuelve a quedar bloqueado para mover la cámara
        ControlCursorJuego cursor = FindAnyObjectByType<ControlCursorJuego>();
        if (cursor != null) cursor.Bloquear();
    }

    /// <summary>Oculta la pausa sin tocar el tiempo (lo usan las transiciones de escena).</summary>
    public void CerrarSinReanudar()
    {
        if (raiz != null) raiz.SetActive(false);
        Abierto = false;
    }

    private void AbrirOpciones()
    {
        raiz.SetActive(false);
        interfaz.Opciones.Abrir(() => { if (Abierto) raiz.SetActive(true); });
    }

    private void SalirAlMenu()
    {
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled)
        {
            _ = FourDie.Multiplayer.CoopSessionMenu.Instance.ExitToMenuAsync();
            return;
        }
        // El tiempo se restaura dentro de la transición; Laberinto3DController guarda la partida al descargarse.
        InterfazGlobal.CargarEscena("MenuScene");
    }
}
