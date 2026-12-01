using UnityEngine;

/// <summary>
/// Vendaje coleccionable: cura vida al recogerlo. Gira y flota para que se vea desde lejos.
/// Al recogerlo lo anuncia por <see cref="GameEvents.OnColeccionableRecogido"/> (HUD, audio, etc.).
/// Necesita un Collider marcado como Trigger.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ColeccionableCura : MonoBehaviour
{
    public float curacion = 20f;
    public string tipo = "Vendaje";

    [Header("Animación")]
    public float velocidadGiro = 90f;
    public float alturaFlotacion = 0.15f;
    public float velocidadFlotacion = 2f;

    private Vector3 posicionBase;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        posicionBase = transform.position;
    }

    private void Update()
    {
        transform.Rotate(0f, velocidadGiro * Time.deltaTime, 0f, Space.World);
        transform.position = posicionBase + Vector3.up * (Mathf.Sin(Time.time * velocidadFlotacion) * alturaFlotacion);
    }

    private void OnTriggerEnter(Collider other)
    {
        Laberinto3DController jugador = other.GetComponentInParent<Laberinto3DController>();
        if (jugador == null || !jugador.EstaActivo) return;

        float curado = jugador.Curar(curacion);
        GameEvents.NotificarColeccionableRecogido(tipo, curado);
        gameObject.SetActive(false);
    }
}
