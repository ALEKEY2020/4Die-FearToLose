using System;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Selección de personaje en la Sala de Contención (MenuLobby).
///   • Elegir con clic sobre el personaje o con A/D y flechas.
///   • Un foco de luz sobre cada personaje: el elegido iluminado, los otros en penumbra parpadeante.
///   • La cámara se desplaza suavemente hacia el elegido y el elegido se agranda un poco.
/// Al arrancar añade solo <see cref="LobbyAmbientacion"/> y <see cref="LobbyInterfaz"/> si faltan.
/// </summary>
public class LobbyCharacterSelector : MonoBehaviour
{
    [Header("Los 3 Modelos 3D en orden: 0=Alberto, 1=Judy, 2=Andrés")]
    public GameObject[] personajes3D = new GameObject[3];

    [Header("Texto superior del Canvas")]
    public TextMeshProUGUI textoSeleccion;

    [Header("Focos de luz")]
    public float intensidadElegido = 20f;
    public float intensidadNoElegido = 2.5f;
    public Color colorElegido = new Color(1f, 0.92f, 0.8f);
    public Color colorNoElegido = new Color(0.55f, 0.65f, 0.85f);
    public float alturaFoco = 3.4f;

    [Header("Cámara")]
    [Tooltip("Cuánto se desplaza la cámara hacia el elegido (0 = nada, 1 = queda centrada en él).")]
    [Range(0f, 1f)] public float seguimientoCamara = 0.35f;
    [Tooltip("Cuánto se acerca la cámara al elegido, en metros.")]
    public float acercamientoCamara = 0.6f;
    public float suavizadoCamara = 3f;

    public static readonly string[] Nombres = { "ALBERTO T.", "JUDY S.", "ANDRÉS O." };

    /// <summary>Se dispara al cambiar de personaje (índice nuevo).</summary>
    public event Action<int> OnSeleccionCambiada;
    public int IndiceActual => indiceActual;

    private int indiceActual = GameSessionManager.PersonajePorDefecto;
    private Light[] focos;
    private Vector3[] escalasBase;
    private Camera camara;
    private Vector3 posicionCamaraBase;
    private Vector3 centroPersonajes;

    private void Start()
    {
        indiceActual = FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled
            ? FourDie.Multiplayer.CoopSessionMenu.Instance.SelectedCharacter
            : GameSessionManager.Instance != null
            ? GameSessionManager.Instance.personajeSeleccionadoIndex
            : GameSessionManager.LeerPersonajeGuardado();

        camara = Camera.main;
        if (camara != null) posicionCamaraBase = camara.transform.position;

        escalasBase = new Vector3[personajes3D.Length];
        int validos = 0;
        for (int i = 0; i < personajes3D.Length; i++)
        {
            if (personajes3D[i] == null) continue;
            escalasBase[i] = personajes3D[i].transform.localScale;
            centroPersonajes += personajes3D[i].transform.position;
            validos++;
        }
        if (validos > 0) centroPersonajes /= validos;

        // El título ya no repite el nombre: ahora va en el expediente
        if (textoSeleccion != null) textoSeleccion.text = "SALA DE CONTENCION";

        DesactivarControlesDeJuego();
        LiberarCursor();
        ConfigurarCollidersDeClic();
        CrearFocos();

        if (GetComponent<LobbyAmbientacion>() == null) gameObject.AddComponent<LobbyAmbientacion>();
        if (GetComponent<LobbyInterfaz>() == null) gameObject.AddComponent<LobbyInterfaz>();

        SeleccionarPorIndice(indiceActual);
    }

    /// <summary>
    /// Los personajes del Lobby son copias del PlayerArmature de Starter Assets: traen su controlador,
    /// su PlayerInput y StarterAssetsInputs, que bloquea el cursor y respondería a A/D. Aquí solo se exhiben.
    /// </summary>
    private void DesactivarControlesDeJuego()
    {
        foreach (GameObject personaje in personajes3D)
        {
            if (personaje == null) continue;

            foreach (StarterAssetsInputs entrada in personaje.GetComponentsInChildren<StarterAssetsInputs>(true))
            {
                entrada.cursorLocked = false;
                entrada.cursorInputForLook = false;
                entrada.move = Vector2.zero;
                entrada.enabled = false;
            }
            foreach (ThirdPersonController controlador in personaje.GetComponentsInChildren<ThirdPersonController>(true))
                controlador.enabled = false;
            foreach (PlayerInput playerInput in personaje.GetComponentsInChildren<PlayerInput>(true))
                playerInput.enabled = false;
        }
    }

    private static void LiberarCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnApplicationFocus(bool tieneFoco)
    {
        if (tieneFoco) LiberarCursor();
    }

    private void ConfigurarCollidersDeClic()
    {
        for (int i = 0; i < personajes3D.Length; i++)
        {
            if (personajes3D[i] == null) continue;

            Collider col = personajes3D[i].GetComponentInChildren<Collider>();
            if (col == null)
            {
                BoxCollider box = personajes3D[i].AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.9f, 0f);
                box.size = new Vector3(0.7f, 1.8f, 0.5f);
            }
        }
    }

    private void CrearFocos()
    {
        focos = new Light[personajes3D.Length];
        Vector3 haciaCamara = camara != null
            ? Vector3.ProjectOnPlane(camara.transform.position - centroPersonajes, Vector3.up).normalized
            : Vector3.back;

        for (int i = 0; i < personajes3D.Length; i++)
        {
            if (personajes3D[i] == null) continue;
            Vector3 pies = personajes3D[i].transform.position;

            GameObject go = new GameObject($"Foco_{Nombres[i]}");
            go.transform.SetParent(transform, false);
            go.transform.position = pies + Vector3.up * alturaFoco + haciaCamara * 1.2f;
            go.transform.LookAt(pies + Vector3.up * 1.0f);

            Light luz = go.AddComponent<Light>();
            luz.type = LightType.Spot;
            luz.range = alturaFoco + 6f;
            luz.spotAngle = 55f;
            luz.innerSpotAngle = 30f;
            luz.shadows = LightShadows.Soft;
            luz.intensity = intensidadNoElegido;
            luz.color = colorNoElegido;
            focos[i] = luz;
        }
    }

    private void Update()
    {
        LeerEntrada();
        AnimarFocosYEscalas();
        MoverCamara();
    }

    private void LeerEntrada()
    {
        if (UIFabrica.EscribiendoTexto) return;
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled &&
            (FourDie.Multiplayer.CoopSessionMenu.Instance.Busy || FourDie.Multiplayer.CoopSessionMenu.Instance.Starting)) return;
        // Teclado: A/D o flechas
        Keyboard teclado = Keyboard.current;
        if (teclado != null)
        {
            if (teclado.aKey.wasPressedThisFrame || teclado.leftArrowKey.wasPressedThisFrame)
                SeleccionarPorIndice((indiceActual + personajes3D.Length - 1) % personajes3D.Length);
            else if (teclado.dKey.wasPressedThisFrame || teclado.rightArrowKey.wasPressedThisFrame)
                SeleccionarPorIndice((indiceActual + 1) % personajes3D.Length);
        }

        // Ratón: clic sobre un personaje (ignorado si el clic cae sobre un botón de la interfaz)
        if (Mouse.current == null || camara == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;

        Ray ray = camara.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 100f)) return;

        for (int i = 0; i < personajes3D.Length; i++)
        {
            if (personajes3D[i] != null &&
                (hit.transform == personajes3D[i].transform || hit.transform.IsChildOf(personajes3D[i].transform)))
            {
                SeleccionarPorIndice(i);
                break;
            }
        }
    }

    private void AnimarFocosYEscalas()
    {
        float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
        for (int i = 0; i < personajes3D.Length; i++)
        {
            if (personajes3D[i] == null) continue;
            bool elegido = i == indiceActual;

            // Escala: el elegido un poco más grande
            Vector3 escalaObjetivo = escalasBase[i] * (elegido ? 1.08f : 0.96f);
            personajes3D[i].transform.localScale = Vector3.Lerp(personajes3D[i].transform.localScale, escalaObjetivo, k);

            if (focos[i] == null) continue;

            // Los no elegidos parpadean de forma irregular, como un tubo fluorescente viejo
            float objetivo = intensidadElegido;
            if (!elegido)
            {
                float ruido = Mathf.PerlinNoise(Time.time * 6f, i * 10f);
                objetivo = intensidadNoElegido * (ruido < 0.25f ? 0.15f : 0.7f + ruido * 0.6f);
            }
            focos[i].intensity = Mathf.Lerp(focos[i].intensity, objetivo, elegido ? k : 0.5f);
            focos[i].color = Color.Lerp(focos[i].color, elegido ? colorElegido : colorNoElegido, k);
        }
    }

    private void MoverCamara()
    {
        if (camara == null || personajes3D[indiceActual] == null) return;

        Vector3 elegido = personajes3D[indiceActual].transform.position;
        Vector3 lateral = Vector3.ProjectOnPlane(elegido - centroPersonajes, Vector3.up) * seguimientoCamara;
        Vector3 haciaElegido = (elegido - posicionCamaraBase);
        haciaElegido.y = 0f;
        Vector3 objetivo = posicionCamaraBase + lateral + haciaElegido.normalized * acercamientoCamara;

        float k = 1f - Mathf.Exp(-suavizadoCamara * Time.deltaTime);
        camara.transform.position = Vector3.Lerp(camara.transform.position, objetivo, k);
    }

    public void SeleccionarPorIndice(int indice)
    {
        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled &&
            (FourDie.Multiplayer.CoopSessionMenu.Instance.Busy || FourDie.Multiplayer.CoopSessionMenu.Instance.Starting)) return;
        indiceActual = Mathf.Clamp(indice, 0, personajes3D.Length - 1);

        if (FourDie.Multiplayer.CoopSessionMenu.OnlineLobbyEnabled)
            FourDie.Multiplayer.CoopSessionMenu.Instance.SelectCharacter(indiceActual);
        else if (GameSessionManager.Instance != null)
            GameSessionManager.Instance.SeleccionarPersonaje(indiceActual);
        else
            GameSessionManager.GuardarPersonaje(indiceActual);

        OnSeleccionCambiada?.Invoke(indiceActual);
    }
}
