using UnityEngine;
using UnityEngine.UI;

public class MenuBackgroundScroller : MonoBehaviour
{
    private RectTransform rectTransform;
    public float speed = 15f;
    private Vector2 startPosition;

    void Start()
    {
        rectTransform = GetComponent<RectTransform>();
        startPosition = rectTransform.anchoredPosition;
    }

    void Update()
    {
        // Desplaza el fondo lentamente en bucle para dar sensación de movimiento ambiental
        float newX = Mathf.Repeat(Time.time * speed, 200f);
        rectTransform.anchoredPosition = startPosition + new Vector2(newX, 0);
    }
}