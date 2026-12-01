using System.Globalization;
using System.Text.RegularExpressions;
using StarterAssets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Bloquea y oculta el cursor mientras se juega en tercera persona.
/// - Se bloquea al entrar a la escena (también al llegar desde el menú, no solo al recuperar el foco).
/// - ESC lo libera; clic izquierdo en el juego lo vuelve a bloquear.
/// - Con el cursor libre la cámara no gira, para poder usar la UI sin que la vista se mueva.
/// - Al salir de la escena (menú, ruleta) lo deja libre y visible.
/// - Sensibilidad de cámara editable en el Inspector (también en Play, se aplica al instante).
/// </summary>
[DisallowMultipleComponent]
public class ControlCursorJuego : MonoBehaviour
{
    [Tooltip("Bloquear el cursor automáticamente al empezar la escena.")]
    public bool bloquearAlIniciar = true;

    [Header("Sensibilidad de cámara")]
    [Tooltip("Multiplicador del mouse. 1 = valor original de Starter Assets.")]
    [Range(0.1f, 5f)] public float sensibilidadMouse = 1f;
    [Tooltip("Multiplicador del stick derecho del mando. 1 = valor original de Starter Assets.")]
    [Range(0.1f, 5f)] public float sensibilidadMando = 1f;

    private static readonly Regex RegexEscala =
        new Regex(@"ScaleVector2\(x=([-\d.eE]+),y=([-\d.eE]+)\)", RegexOptions.Compiled);

    private StarterAssetsInputs inputs;
    private PlayerInput playerInput;
    private float mouseAplicado = -1f;
    private float mandoAplicado = -1f;
    private bool quiereBloqueo;

    public bool EstaBloqueado => quiereBloqueo;

    private void Awake()
    {
        inputs = GetComponent<StarterAssetsInputs>();
        playerInput = GetComponent<PlayerInput>();
    }

    private void Start()
    {
        if (bloquearAlIniciar) Bloquear();
        else Liberar();

        // La sensibilidad del ratón viene del panel de Opciones (guardada en PlayerPrefs)
        sensibilidadMouse = OpcionesJuego.Sensibilidad;
        OpcionesJuego.OnCambiadas += AlCambiarOpciones;
        AplicarSensibilidad();
    }

    private void OnDestroy()
    {
        OpcionesJuego.OnCambiadas -= AlCambiarOpciones;
    }

    private void AlCambiarOpciones()
    {
        sensibilidadMouse = OpcionesJuego.Sensibilidad; // Update la aplica al detectar el cambio
    }

    private void Update()
    {
        // Permite ajustar el slider en Play y sentir el cambio al momento.
        if (!Mathf.Approximately(mouseAplicado, sensibilidadMouse) || !Mathf.Approximately(mandoAplicado, sensibilidadMando))
            AplicarSensibilidad();

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Liberar();
            return;
        }

        if (!quiereBloqueo && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !PunteroSobreUI())
            Bloquear();
    }

    private void OnApplicationFocus(bool tieneFoco)
    {
        if (tieneFoco) AplicarEstado();
    }

    private void OnDisable()
    {
        quiereBloqueo = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Bloquear()
    {
        quiereBloqueo = true;
        AplicarEstado();
    }

    public void Liberar()
    {
        quiereBloqueo = false;
        AplicarEstado();
    }

    private void AplicarEstado()
    {
        Cursor.lockState = quiereBloqueo ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !quiereBloqueo;

        if (inputs != null)
        {
            // Mantener StarterAssetsInputs en sintonía para que su OnApplicationFocus no lo contradiga.
            inputs.cursorLocked = quiereBloqueo;
            inputs.cursorInputForLook = quiereBloqueo;
            if (!quiereBloqueo) inputs.look = Vector2.zero;
        }
    }

    /// <summary>
    /// Escala el processor ScaleVector2 de cada binding de la acción Look partiendo del valor ORIGINAL
    /// del asset (no del anterior), así el multiplicador nunca se acumula. Es un override en memoria:
    /// no modifica StarterAssets.inputactions.
    /// </summary>
    public void AplicarSensibilidad()
    {
        mouseAplicado = sensibilidadMouse;
        mandoAplicado = sensibilidadMando;

        InputAction look = playerInput != null && playerInput.actions != null ? playerInput.actions.FindAction("Look") : null;
        if (look == null) return;

        for (int i = 0; i < look.bindings.Count; i++)
        {
            InputBinding binding = look.bindings[i];
            if (binding.isComposite || binding.isPartOfComposite || string.IsNullOrEmpty(binding.path)) continue;

            float multiplicador;
            if (binding.path.StartsWith("<Pointer>") || binding.path.StartsWith("<Mouse>")) multiplicador = sensibilidadMouse;
            else if (binding.path.StartsWith("<Gamepad>") || binding.path.StartsWith("<Joystick>")) multiplicador = sensibilidadMando;
            else continue;

            look.ApplyBindingOverride(i, new InputBinding { overrideProcessors = EscalarProcesadores(binding.processors, multiplicador) });
        }
    }

    private static string EscalarProcesadores(string procesadores, float multiplicador)
    {
        string Num(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        if (string.IsNullOrEmpty(procesadores))
            return $"ScaleVector2(x={Num(multiplicador)},y={Num(multiplicador)})";

        if (!RegexEscala.IsMatch(procesadores))
            return procesadores + $",ScaleVector2(x={Num(multiplicador)},y={Num(multiplicador)})";

        return RegexEscala.Replace(procesadores, m =>
        {
            float x = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * multiplicador;
            float y = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * multiplicador;
            return $"ScaleVector2(x={Num(x)},y={Num(y)})";
        });
    }

    private static bool PunteroSobreUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
