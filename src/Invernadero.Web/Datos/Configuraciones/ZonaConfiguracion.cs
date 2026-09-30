using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class ZonaConfiguracion : IEntityTypeConfiguration<Zona>
{
    public void Configure(EntityTypeBuilder<Zona> builder)
    {
        builder.Property(z => z.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(z => z.Descripcion).HasMaxLength(200);
        builder.Property(z => z.DispositivoId).HasMaxLength(50).IsRequired();

        builder.HasIndex(z => z.Nombre).IsUnique();
        builder.HasIndex(z => z.DispositivoId).IsUnique();

        // Perfil obligatorio (HU-07.2). No se puede borrar un perfil que esté en uso.
        builder.HasOne(z => z.PerfilCultivo)
            .WithMany(p => p.Zonas)
            .HasForeignKey(z => z.PerfilCultivoId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
