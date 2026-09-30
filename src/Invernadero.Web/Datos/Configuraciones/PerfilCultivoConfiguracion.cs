using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class PerfilCultivoConfiguracion : IEntityTypeConfiguration<PerfilCultivo>
{
    public void Configure(EntityTypeBuilder<PerfilCultivo> builder)
    {
        builder.ToTable("PerfilesCultivo");

        builder.Property(p => p.Nombre).HasMaxLength(50).IsRequired();
        builder.HasIndex(p => p.Nombre).IsUnique();
    }
}
