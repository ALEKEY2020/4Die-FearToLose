using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Efecto de paralaje en el menú: cada capa de la interfaz se desplaza según la posición del ratón,
/// más cuanto más "cerca" está (factor alto). Da sensación de profundidad a una imagen plana.
///
/// Si la lista de capas queda vacía, se usa automáticamente el fondo que tenga <see cref="MenuBackgroundScroller"/>.
/// Es compatible con MenuBackgroundScroller: suma su desplazamiento al que ya tenga la capa.
/// </summary>
public class ParallaxMenu : MonoBehaviour
{
    [Serializable]
    public class Capa
    {
        public RectTransform rect;
        [Tooltip("0 = no se mueve, 1 = se mueve el desplazamiento máximo. Fondo alto, botones bajo.")]
        [Range(-1f, 1f)] public float factor = 0.5f;

        [NonSerialized] public Vector2 offsetAplicado;
        [NonSerialized] public Vector2 ultimaEscrita;
        [NonSerialized] public bool inicializada;
    }

    public List<Capa> capas = new List<Capa>();
    [Tooltip("Desplazamiento máximo en píxeles para una capa con factor 1.")]
    public Vector2 desplazamientoMaximo = new Vector2(35f, 20f);
    [Tooltip("Suavizado del movimiento (más alto = sigue al ratón más rápido).")]
    public float suavizado = 4f;

    private Vector2 objetivo;
    private Vector2 actual;

    private void Start()
    {
        if (capas.Count == 0)
        {
            MenuBackgroundScroller fondo = FindAnyObjectByType<MenuBackgroundScroller>();
            if (fondo != null)
                capas.Add(new Capa { rect = fondo.GetComponent<RectTransform>(), factor = 1f });
        }
    }

    private void LateUpdate()
    {
        // Posición del ratón normalizada a [-1, 1] respecto al centro de la pantalla
        if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
        {
            Vector2 raton = Mouse.current.position.ReadValue();
            objetivo = new Vector2(raton.x / Screen.width * 2f - 1f, raton.y / Screen.height * 2f - 1f);
            objetivo = Vector2.ClampMagnitude(objetivo, 1.5f);
        }

        actual = Vector2.Lerp(actual, objetivo, 1f - Mathf.Exp(-suavizado * Time.unscaledDeltaTime));

        foreach (Capa capa in capas)
        {
            if (capa.rect == null) continue;

            // Base = posición de la capa sin nuestro desplazamiento. Si otro script (p. ej. el scroller)
            // la movió este frame, su valor es la nueva base; si no, se resta el desplazamiento anterior.
            Vector2 posicion = capa.rect.anchoredPosition;
            Vector2 baseCapa = (capa.inicializada && posicion == capa.ultimaEscrita)
                ? posicion - capa.offsetAplicado
                : posicion;

            // Movimiento contrario al ratón: lo lejano parece quedarse atrás
            Vector2 offset = -Vector2.Scale(actual, desplazamientoMaximo) * capa.factor;
            capa.rect.anchoredPosition = baseCapa + offset;

            capa.offsetAplicado = offset;
            capa.ultimaEscrita = capa.rect.anchoredPosition;
            capa.inicializada = true;
        }
    }
}
