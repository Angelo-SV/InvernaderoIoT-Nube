using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Invernadero.Web.Datos;

/// <summary>
/// Acceso a la base de datos SQLite. Las configuraciones de cada tabla están en Datos/Configuraciones.
/// </summary>
public class InvernaderoDbContext(DbContextOptions<InvernaderoDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<PerfilCultivo> PerfilesCultivo => Set<PerfilCultivo>();
    public DbSet<Zona> Zonas => Set<Zona>();
    public DbSet<Lectura> Lecturas => Set<Lectura>();
    public DbSet<Actuador> Actuadores => Set<Actuador>();
    public DbSet<PeriodoRiego> PeriodosRiego => Set<PeriodoRiego>();
    public DbSet<RiegoProgramado> RiegosProgramados => Set<RiegoProgramado>();
    public DbSet<Alerta> Alertas => Set<Alerta>();
    public DbSet<EventoSistema> EventosSistema => Set<EventoSistema>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InvernaderoDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Los enums se guardan como texto para que la base de datos sea legible.
        configurationBuilder.Properties<Rol>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ModoZona>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoActuador>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<Variable>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoAlerta>().HaveConversion<string>().HaveMaxLength(30);
        configurationBuilder.Properties<Severidad>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<EstadoAlerta>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<OrigenAccion>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoEvento>().HaveConversion<string>().HaveMaxLength(30);

        // Todas las fechas se guardan en UTC (RNF-19). SQLite no guarda el "Kind",
        // así que al leer se marca de nuevo como Utc. (También aplica a DateTime?.)
        configurationBuilder.Properties<DateTime>().HaveConversion<ConvertidorFechaUtc>();
    }

    public class ConvertidorFechaUtc() : ValueConverter<DateTime, DateTime>(
        fecha => fecha,
        fecha => DateTime.SpecifyKind(fecha, DateTimeKind.Utc));
}
