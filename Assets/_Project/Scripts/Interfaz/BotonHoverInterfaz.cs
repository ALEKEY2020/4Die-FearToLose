using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Cambia el color del botón al pasar el ratón (también con tiempo pausado).</summary>
public class BotonHoverInterfaz : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    private Image imagen;
    private Color normal;
    private Color hover;

    public void Configurar(Image img, Color colorNormal, Color colorHover)
    {
        imagen = img;
        normal = colorNormal;
        hover = colorHover;
    }

    public void OnPointerEnter(PointerEventData e) => imagen.color = hover;
    public void OnPointerExit(PointerEventData e) => imagen.color = normal;
    public void OnSelect(BaseEventData e) => imagen.color = hover;
    public void OnDeselect(BaseEventData e) => imagen.color = normal;
    private void OnDisable() { if (imagen != null) imagen.color = normal; }
}
