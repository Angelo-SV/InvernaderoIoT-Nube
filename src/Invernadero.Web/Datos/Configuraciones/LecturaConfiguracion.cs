using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class LecturaConfiguracion : IEntityTypeConfiguration<Lectura>
{
    public void Configure(EntityTypeBuilder<Lectura> builder)
    {
        builder.Property(l => l.DispositivoId).HasMaxLength(50).IsRequired();

        builder.HasOne<Zona>()
            .WithMany()
            .HasForeignKey(l => l.ZonaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Las gráficas y reportes siempre consultan por zona y rango de fechas (RNF-08).
        builder.HasIndex(l => new { l.ZonaId, l.FechaUtc });
    }
}
