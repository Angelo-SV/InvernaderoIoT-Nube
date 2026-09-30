using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class RiegoProgramadoConfiguracion : IEntityTypeConfiguration<RiegoProgramado>
{
    public void Configure(EntityTypeBuilder<RiegoProgramado> builder)
    {
        builder.ToTable("RiegosProgramados");

        builder.HasOne<Zona>()
            .WithMany()
            .HasForeignKey(r => r.ZonaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
