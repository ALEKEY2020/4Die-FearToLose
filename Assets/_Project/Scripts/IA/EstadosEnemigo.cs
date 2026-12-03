using UnityEngine;

/// <summary>
/// Estado base de la máquina de estados finita (FSM) del Guardián.
/// Cada estado solo implementa la fase ACTUAR; las transiciones se deciden en
/// <see cref="EnemigoGuardianIA.Pensar"/> para tener toda la lógica de decisión en un solo lugar.
/// </summary>
public abstract class EstadoEnemigo
{
    protected readonly EnemigoGuardianIA ia;

    protected EstadoEnemigo(EnemigoGuardianIA ia)
    {
        this.ia = ia;
    }

    public abstract EnemigoGuardianIA.TipoEstado Tipo { get; }
    public virtual void Entrar() { }
    public abstract void Actualizar();
    public virtual void Salir() { }
}

/// <summary>Recorre la ruta de patrulla en bucle, esperando un momento en cada punto.</summary>
public class EstadoPatrullar : EstadoEnemigo
{
    private int indicePunto = -1;
    private float espera;

    public EstadoPatrullar(EnemigoGuardianIA ia) : base(ia) { }
    public override EnemigoGuardianIA.TipoEstado Tipo => EnemigoGuardianIA.TipoEstado.Patrullar;

    public override void Entrar()
    {
        espera = 0f;
        // Al volver de una persecución, retomar desde el punto de patrulla más cercano.
        indicePunto = ia.IndicePuntoPatrullaMasCercano();
    }

    public override void Actualizar()
    {
        if (ia.RutaPatrulla.Count == 0)
        {
            ia.Detener();
            return;
        }

        if (espera > 0f)
        {
            espera -= Time.deltaTime;
            ia.Detener();
            if (espera <= 0f) indicePunto = (indicePunto + 1) % ia.RutaPatrulla.Count;
            return;
        }

        bool llego = ia.SeguirCamino(ia.RutaPatrulla[indicePunto], ia.velocidadPatrulla);
        if (llego) espera = ia.esperaEnPunto;
    }
}

/// <summary>Va al último punto donde vio u oyó al jugador y mira alrededor antes de rendirse.</summary>
public class EstadoInvestigar : EstadoEnemigo
{
    private float tiempoBuscando;
    private bool llego;

    public bool Terminado { get; private set; }

    public EstadoInvestigar(EnemigoGuardianIA ia) : base(ia) { }
    public override EnemigoGuardianIA.TipoEstado Tipo => EnemigoGuardianIA.TipoEstado.Investigar;

    public override void Entrar() => ReiniciarBusqueda();

    /// <summary>Se llama cuando aparece una pista nueva mientras ya se investiga.</summary>
    public void ReiniciarBusqueda()
    {
        tiempoBuscando = 0f;
        llego = false;
        Terminado = false;
    }

    public override void Actualizar()
    {
        if (!llego)
        {
            llego = ia.SeguirCamino(ia.PuntoInvestigacion, ia.velocidadInvestigar);
            return;
        }

        // Ya en el sitio: girar para "buscar" durante un tiempo
        ia.Detener();
        ia.Girar(120f * Time.deltaTime);
        tiempoBuscando += Time.deltaTime;
        if (tiempoBuscando >= ia.tiempoBusqueda) Terminado = true;
    }
}

/// <summary>Corre hacia el jugador, recalculando el camino A* mientras se mueve.</summary>
public class EstadoPerseguir : EstadoEnemigo
{
    public EstadoPerseguir(EnemigoGuardianIA ia) : base(ia) { }
    public override EnemigoGuardianIA.TipoEstado Tipo => EnemigoGuardianIA.TipoEstado.Perseguir;

    public override void Actualizar()
    {
        ia.SeguirCamino(ia.Percepcion.UltimaPosicionVista, ia.velocidadPersecucion);
    }
}

/// <summary>Se detiene frente al jugador y golpea con una cadencia fija.</summary>
public class EstadoAtacar : EstadoEnemigo
{
    private float tiempoGolpe;
    private bool golpeAplicado;

    public EstadoAtacar(EnemigoGuardianIA ia) : base(ia) { }
    public override EnemigoGuardianIA.TipoEstado Tipo => EnemigoGuardianIA.TipoEstado.Atacar;

    public override void Entrar()
    {
        EmpezarGolpe();
    }

    public override void Actualizar()
    {
        ia.Detener();
        if (ia.Percepcion.Jugador != null) ia.MirarHacia(ia.Percepcion.Jugador.position);

        tiempoGolpe += Time.deltaTime;
        if (!golpeAplicado && tiempoGolpe >= ia.preparacionAtaque)
        {
            golpeAplicado = true;
            ia.GolpearJugador();
        }
        if (golpeAplicado && tiempoGolpe >= ia.cadenciaAtaque) EmpezarGolpe();
    }

    /// <summary>Levanta el brazo; el daño llega tras 'preparacionAtaque', así que el golpe se puede esquivar.</summary>
    private void EmpezarGolpe()
    {
        tiempoGolpe = 0f;
        golpeAplicado = false;
        ia.IniciarGolpe();
    }
}
