using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class EventoSistemaConfiguracion : IEntityTypeConfiguration<EventoSistema>
{
    public void Configure(EntityTypeBuilder<EventoSistema> builder)
    {
        builder.ToTable("EventosSistema");

        builder.Property(e => e.Accion).HasMaxLength(20);
        builder.Property(e => e.Regla).HasMaxLength(20);
        builder.Property(e => e.Descripcion).HasMaxLength(300).IsRequired();

        builder.HasOne<Zona>()
            .WithMany()
            .HasForeignKey(e => e.ZonaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(e => e.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        // "Últimos eventos" siempre ordena por fecha.
        builder.HasIndex(e => e.FechaUtc);
    }
}
