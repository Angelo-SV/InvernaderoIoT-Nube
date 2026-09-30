using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class PeriodoRiegoConfiguracion : IEntityTypeConfiguration<PeriodoRiego>
{
    public void Configure(EntityTypeBuilder<PeriodoRiego> builder)
    {
        builder.ToTable("PeriodosRiego");

        builder.HasOne<Zona>()
            .WithMany()
            .HasForeignKey(p => p.ZonaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.ZonaId, p.InicioUtc });
    }
}
