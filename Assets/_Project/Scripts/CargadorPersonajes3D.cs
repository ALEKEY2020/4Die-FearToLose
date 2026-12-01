using UnityEngine;
using StarterAssets;

public class CargadorPersonaje3D : MonoBehaviour
{
    [Header("Modelos 3D y Avatares (0=Alberto, 1=Judy, 2=Andrés)")]
    public GameObject[] modelosPersonajes = new GameObject[3];
    public Avatar[] avataresPersonajes = new Avatar[3];

    private Animator animatorPrincipal;
    private ThirdPersonController thirdPerson;

    void Awake()
    {
        animatorPrincipal = GetComponent<Animator>();
        thirdPerson = GetComponent<ThirdPersonController>();
        ActivarModeloSeleccionado();
    }

    private void ActivarModeloSeleccionado()
    {
        int indice = (GameSessionManager.Instance != null)
            ? GameSessionManager.Instance.personajeSeleccionadoIndex
            : PlayerPrefs.GetInt("PersonajeSeleccionado", 2);

        indice = Mathf.Clamp(indice, 0, modelosPersonajes.Length - 1);

        if (modelosPersonajes[indice] == null)
        {
            for (int i = 0; i < modelosPersonajes.Length; i++)
            {
                if (modelosPersonajes[i] != null)
                {
                    indice = i;
                    break;
                }
            }
        }

        for (int i = 0; i < modelosPersonajes.Length; i++)
        {
            if (modelosPersonajes[i] != null)
                modelosPersonajes[i].SetActive(i == indice);
        }

        if (animatorPrincipal != null && avataresPersonajes != null && indice < avataresPersonajes.Length)
        {
            if (avataresPersonajes[indice] != null)
            {
                animatorPrincipal.avatar = avataresPersonajes[indice];
                animatorPrincipal.Rebind();
            }
        }
    }
}