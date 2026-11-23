using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CustomButtonEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private RectTransform rectTransform;
    private Image buttonImage;
    private Vector3 originalScale;

    [Header("Configuración de Animación")]
    public float hoverScale = 1.08f;
    public float transitionSpeed = 15f;

    [Header("Colores Temáticos")]
    public Color normalColor = new Color(0.8f, 0.8f, 0.8f, 1f);
    public Color hoverColor = new Color(0.85f, 0.15f, 0.15f, 1f);

    private bool isHovered = false;

    void Start()
    {
        rectTransform = GetComponent<RectTransform>();
        buttonImage = GetComponent<Image>();
        originalScale = rectTransform.localScale;

        if (buttonImage != null)
        {
            buttonImage.color = normalColor;
        }
    }

    void Update()
    {
        Vector3 targetScale = isHovered ? originalScale * hoverScale : originalScale;
        rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, targetScale, Time.deltaTime * transitionSpeed);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        if (buttonImage != null) buttonImage.color = hoverColor;
        // Opcional: Aquí puedes disparar un sonido de "Hover" si tienes un AudioSource global
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        if (buttonImage != null) buttonImage.color = normalColor;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        rectTransform.localScale = originalScale * 0.92f;
        
        // Ejemplo: Reproducir un sonido al hacer clic si el objeto tiene un AudioSource
        AudioSource audioSource = GetComponent<AudioSource>();
        if (audioSource != null && audioSource.clip != null)
        {
            audioSource.Play();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        rectTransform.localScale = isHovered ? originalScale * hoverScale : originalScale;
    }
}