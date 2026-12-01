using UnityEngine;

/// <summary>Un efecto reutilizable del pool. Vuelve solo al pool cuando sus partículas terminan.</summary>
public class EfectoEsquirlas : MonoBehaviour
{
    private PoolEsquirlasCristal duenio;
    private ParticleSystem sistema;
    private ParticleSystemRenderer render;

    public void Inicializar(PoolEsquirlasCristal pool, ParticleSystem ps, ParticleSystemRenderer rend)
    {
        duenio = pool;
        sistema = ps;
        render = rend;
    }

    public void Reproducir(Vector3 punto, Vector3 normal, Material material)
    {
        transform.SetPositionAndRotation(punto, Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up));
        if (material != null) render.sharedMaterial = material;
        sistema.Clear(true);
        sistema.Play(true);
    }

    private void OnParticleSystemStopped()
    {
        if (duenio != null) duenio.Devolver(this);
    }
}
