using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rejilla de navegación generada automáticamente sobre el laberinto y búsqueda de caminos con A*.
///
/// 1. En Start se recorre el área del laberinto en celdas de <see cref="tamanoCelda"/>.
///    Una celda es caminable si debajo hay suelo y no choca con ninguna pared (cápsula del tamaño del agente).
/// 2. <see cref="BuscarCamino"/> ejecuta A* con 8 vecinos (sin cortar esquinas) y heurística octil.
/// </summary>
[DefaultExecutionOrder(-40)] // Se construye antes de que los enemigos pidan caminos en su Start.
public class GridNavegacion : MonoBehaviour
{
    public static GridNavegacion Instancia { get; private set; }

    [Header("Área (tamaño 0 = se calcula con las paredes 'CristalPeligro')")]
    public Vector3 centro;
    public Vector2 tamano;               // X = ancho, Y = largo (eje Z del mundo)
    public float margen = 2f;

    [Header("Rejilla")]
    [Range(0.25f, 2f)] public float tamanoCelda = 0.5f;
    public float radioAgente = 0.35f;
    public float alturaAgente = 1.6f;
    public LayerMask capasObstaculo = ~0;
    public string etiquetaParedes = "CristalPeligro";

    [Header("Depuración")]
    public bool dibujarGizmos = true;

    private Nodo[,] nodos;
    private int ancho, largo;
    private Vector3 origen;               // Esquina mínima (X, Z) de la rejilla
    private float alturaRayo;
    private float desnivelMaximo = float.PositiveInfinity;
    private int busquedaActual;           // Sello para no reiniciar todos los nodos en cada búsqueda
    private readonly MonticuloNodos abiertos = new MonticuloNodos();

    public bool Lista => nodos != null;
    public int CeldasCaminables { get; private set; }

    private class Nodo
    {
        public int x, z;
        public Vector3 posicion;
        public bool caminable;

        // Datos de A* (válidos solo si busqueda == busquedaActual)
        public int busqueda;
        public float g, h;
        public bool cerrado;
        public Nodo padre;
        public int indiceMonticulo;
        public float F => g + h;
    }

    private void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Debug.LogWarning("[4Die IA] Hay más de una GridNavegacion en la escena; se usa la primera.");
            return;
        }
        Instancia = this;
    }

    private void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
    }

    private void Start()
    {
        Construir();
    }

    internal void AjustarAgenteCooperativo(CharacterController cuerpo)
    {
        radioAgente = cuerpo.radius;
        alturaAgente = cuerpo.height;
        desnivelMaximo = cuerpo.stepOffset;
    }

    // ------------------------------------------------------------------ Construcción

    public void Construir()
    {
        if (tamano.x <= 0f || tamano.y <= 0f) CalcularAreaDesdeParedes();

        ancho = Mathf.Max(1, Mathf.CeilToInt(tamano.x / tamanoCelda));
        largo = Mathf.Max(1, Mathf.CeilToInt(tamano.y / tamanoCelda));
        origen = new Vector3(centro.x - tamano.x * 0.5f, centro.y, centro.z - tamano.y * 0.5f);
        nodos = new Nodo[ancho, largo];
        CeldasCaminables = 0;

        for (int x = 0; x < ancho; x++)
        {
            for (int z = 0; z < largo; z++)
            {
                Vector3 p = new Vector3(origen.x + (x + 0.5f) * tamanoCelda, 0f, origen.z + (z + 0.5f) * tamanoCelda);
                bool caminable = EvaluarCelda(ref p);
                nodos[x, z] = new Nodo { x = x, z = z, posicion = p, caminable = caminable };
                if (caminable) CeldasCaminables++;
            }
        }

        Debug.Log($"[4Die IA] Rejilla A* lista: {ancho}x{largo} celdas, {CeldasCaminables} caminables.");
    }

    private void CalcularAreaDesdeParedes()
    {
        GameObject[] paredes;
        try { paredes = GameObject.FindGameObjectsWithTag(etiquetaParedes); }
        catch (UnityException) { paredes = new GameObject[0]; }

        bool hayLimites = false;
        Bounds limites = new Bounds();
        foreach (GameObject pared in paredes)
        {
            foreach (Collider col in pared.GetComponentsInChildren<Collider>())
            {
                if (!hayLimites) { limites = col.bounds; hayLimites = true; }
                else limites.Encapsulate(col.bounds);
            }
        }

        if (!hayLimites)
        {
            limites = new Bounds(transform.position, new Vector3(50f, 10f, 50f));
            Debug.LogWarning($"[4Die IA] No se encontraron paredes con la etiqueta '{etiquetaParedes}'. Se usa un área de 50x50 alrededor de {name}.");
        }

        limites.Expand(new Vector3(margen * 2f, 0f, margen * 2f));
        centro = limites.center;
        tamano = new Vector2(limites.size.x, limites.size.z);
        alturaRayo = limites.max.y + 2f;
    }

    /// <summary>Busca el suelo bajo la celda y comprueba que el agente quepa sin tocar paredes.</summary>
    private bool EvaluarCelda(ref Vector3 p)
    {
        float desde = alturaRayo > 0f ? alturaRayo : centro.y + 20f;
        Vector3 inicio = new Vector3(p.x, desde, p.z);
        RaycastHit[] golpes = Physics.RaycastAll(inicio, Vector3.down, desde - centro.y + 30f, capasObstaculo, QueryTriggerInteraction.Ignore);
        System.Array.Sort(golpes, (a, b) => a.distance.CompareTo(b.distance));

        RaycastHit? suelo = null;
        foreach (RaycastHit g in golpes)
        {
            if (EsAgente(g.collider)) continue;
            suelo = g;
            break;
        }

        if (suelo == null) { p.y = centro.y; return false; }
        p.y = suelo.Value.point.y;

        // Lo primero que hay debajo es una pared -> no es suelo
        if (suelo.Value.collider.CompareTag(etiquetaParedes)) return false;

        Vector3 abajo = p + Vector3.up * (radioAgente + 0.1f);
        Vector3 arriba = p + Vector3.up * Mathf.Max(radioAgente + 0.1f, alturaAgente - radioAgente);
        foreach (Collider c in Physics.OverlapCapsule(abajo, arriba, radioAgente, capasObstaculo, QueryTriggerInteraction.Ignore))
        {
            if (EsAgente(c) || c == suelo.Value.collider) continue;
            return false;
        }
        return true;
    }

    /// <summary>Jugador y enemigos usan CharacterController: no deben bloquear la rejilla.</summary>
    private static bool EsAgente(Collider c)
    {
        return c is CharacterController || c.GetComponentInParent<CharacterController>() != null;
    }

    // ------------------------------------------------------------------ Consultas

    private Nodo NodoEn(Vector3 mundo)
    {
        int x = Mathf.FloorToInt((mundo.x - origen.x) / tamanoCelda);
        int z = Mathf.FloorToInt((mundo.z - origen.z) / tamanoCelda);
        if (x < 0 || z < 0 || x >= ancho || z >= largo) return null;
        return nodos[x, z];
    }

    private Nodo NodoCaminableMasCercano(Vector3 mundo, int radioMaximo = 6)
    {
        if (!Lista) return null;
        int cx = Mathf.Clamp(Mathf.FloorToInt((mundo.x - origen.x) / tamanoCelda), 0, ancho - 1);
        int cz = Mathf.Clamp(Mathf.FloorToInt((mundo.z - origen.z) / tamanoCelda), 0, largo - 1);
        if (nodos[cx, cz].caminable) return nodos[cx, cz];

        // Búsqueda en anillos crecientes alrededor de la celda pedida
        for (int r = 1; r <= radioMaximo; r++)
        {
            Nodo mejor = null;
            float mejorDist = float.MaxValue;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue; // solo el borde del anillo
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= ancho || z >= largo || !nodos[x, z].caminable) continue;
                    float d = (nodos[x, z].posicion - mundo).sqrMagnitude;
                    if (d < mejorDist) { mejorDist = d; mejor = nodos[x, z]; }
                }
            }
            if (mejor != null) return mejor;
        }
        return null;
    }

    public bool EsCaminable(Vector3 mundo)
    {
        Nodo n = NodoEn(mundo);
        return n != null && n.caminable;
    }

    /// <summary>Devuelve un punto caminable al azar dentro de un radio (para generar rutas de patrulla).</summary>
    public bool PuntoCaminableAleatorio(Vector3 cerca, float radio, out Vector3 punto)
    {
        for (int intento = 0; intento < 30; intento++)
        {
            Vector2 r = Random.insideUnitCircle * radio;
            Nodo n = NodoEn(cerca + new Vector3(r.x, 0f, r.y));
            if (n != null && n.caminable)
            {
                punto = n.posicion;
                return true;
            }
        }
        punto = cerca;
        return false;
    }

    // ------------------------------------------------------------------ A*

    /// <summary>
    /// Camino más corto entre dos puntos del mundo, como lista de puntos (ya simplificada).
    /// Devuelve null si no hay camino.
    /// </summary>
    public List<Vector3> BuscarCamino(Vector3 desde, Vector3 hasta)
    {
        Nodo inicio = NodoCaminableMasCercano(desde);
        Nodo fin = NodoCaminableMasCercano(hasta);
        if (inicio == null || fin == null) return null;
        if (inicio == fin) return new List<Vector3> { fin.posicion };

        busquedaActual++;
        abiertos.Limpiar();

        Preparar(inicio);
        inicio.g = 0f;
        inicio.h = Heuristica(inicio, fin);
        abiertos.Agregar(inicio);

        while (abiertos.Cantidad > 0)
        {
            Nodo actual = abiertos.ExtraerMinimo();
            if (actual == fin) return ReconstruirCamino(fin);
            actual.cerrado = true;

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = actual.x + dx, nz = actual.z + dz;
                    if (nx < 0 || nz < 0 || nx >= ancho || nz >= largo) continue;

                    Nodo vecino = nodos[nx, nz];
                    if (!PasoValido(actual, vecino)) continue;

                    // Diagonal solo si los dos lados están libres (no atravesar esquinas de pared)
                    bool diagonal = dx != 0 && dz != 0;
                    if (diagonal && (!PasoValido(actual, nodos[actual.x + dx, actual.z])
                        || !PasoValido(actual, nodos[actual.x, actual.z + dz])))
                        continue;

                    Preparar(vecino);
                    if (vecino.cerrado) continue;

                    float nuevoG = actual.g + (diagonal ? 1.41421356f : 1f);
                    bool estaAbierto = vecino.indiceMonticulo >= 0;
                    if (estaAbierto && nuevoG >= vecino.g) continue;

                    vecino.g = nuevoG;
                    vecino.h = Heuristica(vecino, fin);
                    vecino.padre = actual;

                    if (estaAbierto) abiertos.Actualizar(vecino);
                    else abiertos.Agregar(vecino);
                }
            }
        }

        return null; // No hay camino
    }

    private bool PasoValido(Nodo desde, Nodo hasta)
        => hasta.caminable && Mathf.Abs(hasta.posicion.y - desde.posicion.y) <= desnivelMaximo;

    private void Preparar(Nodo n)
    {
        if (n.busqueda == busquedaActual) return;
        n.busqueda = busquedaActual;
        n.g = float.MaxValue;
        n.h = 0f;
        n.cerrado = false;
        n.padre = null;
        n.indiceMonticulo = -1;
    }

    /// <summary>Distancia octil: exacta para movimiento en 8 direcciones.</summary>
    private static float Heuristica(Nodo a, Nodo b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dz = Mathf.Abs(a.z - b.z);
        return (dx + dz) + (1.41421356f - 2f) * Mathf.Min(dx, dz);
    }

    private static List<Vector3> ReconstruirCamino(Nodo fin)
    {
        List<Vector3> camino = new List<Vector3>();
        for (Nodo n = fin; n != null; n = n.padre) camino.Add(n.posicion);
        camino.Reverse();

        // Quitar puntos intermedios que siguen la misma dirección
        if (camino.Count <= 2) return camino;
        List<Vector3> simple = new List<Vector3> { camino[0] };
        for (int i = 1; i < camino.Count - 1; i++)
        {
            Vector3 d1 = (camino[i] - camino[i - 1]).normalized;
            Vector3 d2 = (camino[i + 1] - camino[i]).normalized;
            if (Vector3.Dot(d1, d2) < 0.999f) simple.Add(camino[i]);
        }
        simple.Add(camino[camino.Count - 1]);
        return simple;
    }

    // ------------------------------------------------------------------ Montículo binario (lista abierta)

    private class MonticuloNodos
    {
        private readonly List<Nodo> datos = new List<Nodo>(256);
        public int Cantidad => datos.Count;

        public void Limpiar() => datos.Clear();

        public void Agregar(Nodo n)
        {
            n.indiceMonticulo = datos.Count;
            datos.Add(n);
            Subir(n.indiceMonticulo);
        }

        public Nodo ExtraerMinimo()
        {
            Nodo min = datos[0];
            int ultimo = datos.Count - 1;
            Mover(ultimo, 0);
            datos.RemoveAt(ultimo);
            if (datos.Count > 0) Bajar(0);
            min.indiceMonticulo = -1;
            return min;
        }

        public void Actualizar(Nodo n) => Subir(n.indiceMonticulo);

        private bool Menor(Nodo a, Nodo b) => a.F < b.F || (Mathf.Approximately(a.F, b.F) && a.h < b.h);

        private void Subir(int i)
        {
            while (i > 0)
            {
                int padre = (i - 1) / 2;
                if (!Menor(datos[i], datos[padre])) break;
                Intercambiar(i, padre);
                i = padre;
            }
        }

        private void Bajar(int i)
        {
            while (true)
            {
                int izq = i * 2 + 1, der = izq + 1, menor = i;
                if (izq < datos.Count && Menor(datos[izq], datos[menor])) menor = izq;
                if (der < datos.Count && Menor(datos[der], datos[menor])) menor = der;
                if (menor == i) break;
                Intercambiar(i, menor);
                i = menor;
            }
        }

        private void Intercambiar(int a, int b)
        {
            (datos[a], datos[b]) = (datos[b], datos[a]);
            datos[a].indiceMonticulo = a;
            datos[b].indiceMonticulo = b;
        }

        private void Mover(int desde, int hasta)
        {
            datos[hasta] = datos[desde];
            datos[hasta].indiceMonticulo = hasta;
        }
    }

    // ------------------------------------------------------------------ Gizmos

    private void OnDrawGizmosSelected()
    {
        if (!dibujarGizmos) return;

        if (!Lista)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(centro, new Vector3(tamano.x, 0.1f, tamano.y));
            return;
        }

        if (ancho * largo > 60000) return; // Demasiadas celdas para dibujar con fluidez
        Vector3 cubo = new Vector3(tamanoCelda * 0.8f, 0.05f, tamanoCelda * 0.8f);
        foreach (Nodo n in nodos)
        {
            Gizmos.color = n.caminable ? new Color(0f, 1f, 0f, 0.35f) : new Color(1f, 0f, 0f, 0.15f);
            Gizmos.DrawCube(n.posicion + Vector3.up * 0.05f, cubo);
        }
    }
}
