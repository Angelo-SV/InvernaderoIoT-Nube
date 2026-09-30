using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invernadero.Web.Datos.Configuraciones;

public class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.Property(u => u.Nombre).HasMaxLength(100).IsRequired();
        builder.Property(u => u.Correo).HasMaxLength(150).IsRequired();
        builder.Property(u => u.HashContrasena).IsRequired();

        // El correo se guarda en minúsculas, así que un índice único simple basta.
        builder.HasIndex(u => u.Correo).IsUnique();
    }
}
