using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class ActuadorConfiguracion : IEntityTypeConfiguration<Actuador>
{
    public void Configure(EntityTypeBuilder<Actuador> builder)
    {
        builder.ToTable("Actuadores");

        builder.HasOne<Zona>()
            .WithMany(z => z.Actuadores)
            .HasForeignKey(a => a.ZonaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cada zona tiene un solo actuador de cada tipo.
        builder.HasIndex(a => new { a.ZonaId, a.Tipo }).IsUnique();
    }
}
