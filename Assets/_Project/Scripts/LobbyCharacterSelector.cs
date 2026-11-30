using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class LobbyCharacterSelector : MonoBehaviour
{
    [Header("Los 3 Modelos 3D en orden: 0=Alberto, 1=Judy, 2=Andrés")]
    public GameObject[] personajes3D = new GameObject[3];

    [Header("Texto superior del Canvas")]
    public TextMeshProUGUI textoSeleccion;

    private readonly string[] nombres = { "ALBERTO T.", "JUDY S.", "ANDRÉS O." };
    private int indiceActual = 2; // Andrés por defecto

    private void Start()
    {
        if (GameSessionManager.Instance != null)
        {
            indiceActual = GameSessionManager.Instance.personajeSeleccionadoIndex;
        }
        else
        {
            indiceActual = PlayerPrefs.GetInt("PersonajeSeleccionado", 2);
        }

        ConfigurarCollidersDeClic();
        AplicarSeleccion(indiceActual);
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

    private void Update()
    {
        if (Mouse.current == null || Camera.main == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, 100f))
            {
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
        }
    }

    public void SeleccionarPorIndice(int indice)
    {
        indiceActual = Mathf.Clamp(indice, 0, 2);
        AplicarSeleccion(indiceActual);

        if (GameSessionManager.Instance != null)
        {
            GameSessionManager.Instance.SeleccionarPersonaje(indiceActual);
        }

        PlayerPrefs.SetInt("PersonajeSeleccionado", indiceActual);
        PlayerPrefs.Save();
    }

    private void AplicarSeleccion(int indice)
    {
        for (int i = 0; i < personajes3D.Length; i++)
        {
            if (personajes3D[i] == null) continue;
            personajes3D[i].transform.localScale = (i == indice) ? Vector3.one * 1.10f : Vector3.one * 0.95f;
        }

        if (textoSeleccion != null)
        {
            textoSeleccion.text = $"SALA DE CONTENCION - ELEGIDO: {nombres[indice]}";
        }
    }
}