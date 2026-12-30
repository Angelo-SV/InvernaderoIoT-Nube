using Invernadero.Simulacion;

namespace Invernadero.Web.Configuracion;

/// <summary>
/// Sección "Demo" de appsettings.json (CLAUDE.md §11): con Activo = true la propia web simula los
/// dispositivos de la lista, para que la versión publicada tenga datos sin depender de otro equipo.
/// </summary>
public class OpcionesDemo
{
    public const string Seccion = "Demo";

    /// <summary>Apagado por defecto. En Azure se enciende con la variable Demo__Activo=true.</summary>
    public bool Activo { get; set; }

    /// <summary>Cada cuántos segundos publica cada dispositivo una lectura.</summary>
    public int IntervaloSegundos { get; set; } = 5;

    /// <summary>Dispositivos simulados. Su DispositivoId debe ser el de una zona registrada.</summary>
    public List<ConfiguracionDispositivo> Dispositivos { get; set; } = [];
}
