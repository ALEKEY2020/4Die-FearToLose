using UnityEngine;

/// <summary>
/// Zona de daño (suelo electrificado, foso, ácido...). Necesita un Collider marcado como Trigger.
/// Mientras el jugador esté dentro recibe daño por segundo; con <see cref="eliminarAlInstante"/>
/// lo elimina al entrar (útil para fosos bajo las plataformas móviles).
/// </summary>
[RequireComponent(typeof(Collider))]
public class ZonaPeligro : MonoBehaviour
{
    public string nombreFuente = "LA ZONA ELECTRIFICADA";
    public float danioPorSegundo = 25f;
    public bool eliminarAlInstante = false;

    private Laberinto3DController jugadorDentro;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (!col.isTrigger)
        {
            Debug.LogWarning($"[4Die] {name}: el Collider de la ZonaPeligro debe ser Trigger. Se marca automáticamente.");
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Laberinto3DController jugador = other.GetComponentInParent<Laberinto3DController>();
        if (jugador == null) return;

        jugadorDentro = jugador;
        if (eliminarAlInstante)
            jugador.RecibirDanio(jugador.state.currentHP, nombreFuente);
    }

    private void OnTriggerExit(Collider other)
    {
        if (jugadorDentro != null && other.GetComponentInParent<Laberinto3DController>() == jugadorDentro)
            jugadorDentro = null;
    }

    private void Update()
    {
        // El daño continuo se aplica aquí (y no en OnTriggerStay) para que sea independiente de la física.
        if (jugadorDentro != null && !eliminarAlInstante && jugadorDentro.EstaActivo)
            jugadorDentro.RecibirDanio(danioPorSegundo * Time.deltaTime, nombreFuente);
    }
}
