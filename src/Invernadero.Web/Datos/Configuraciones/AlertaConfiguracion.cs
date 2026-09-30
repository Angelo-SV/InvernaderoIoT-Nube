using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class AlertaConfiguracion : IEntityTypeConfiguration<Alerta>
{
    public void Configure(EntityTypeBuilder<Alerta> builder)
    {
        builder.Property(a => a.Mensaje).HasMaxLength(300).IsRequired();
        builder.Property(a => a.Comentario).HasMaxLength(500);

        builder.HasOne<Zona>()
            .WithMany()
            .HasForeignKey(a => a.ZonaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(a => a.AtendidaPorUsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        // Para buscar rápido la alerta activa de una zona (deduplicación, RN-17).
        builder.HasIndex(a => new { a.ZonaId, a.Estado });
    }
}
