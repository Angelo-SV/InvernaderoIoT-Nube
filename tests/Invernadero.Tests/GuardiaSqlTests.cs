using System.Text.RegularExpressions;

namespace Invernadero.Tests;

/// <summary>
/// RNF-13: las consultas usan solo LINQ / EF Core (parametrizadas). Esta prueba revisa el código
/// fuente de la aplicación y falla si aparece SQL escrito a mano, salvo las únicas excepciones permitidas:
/// las dos instrucciones constantes que fijan el modo de diario de SQLite al arrancar (WAL en local,
/// DELETE en Azure, ver CLAUDE.md §11).
/// </summary>
public class GuardiaSqlTests
{
    private static readonly Regex SqlCrudo =
        new(@"\b(FromSql\w*|ExecuteSql\w*|SqlQuery\w*|SqliteCommand|CreateCommand)\b");

    private static readonly string[] ExcepcionesPermitidas =
    [
        "ExecuteSqlRawAsync(\"PRAGMA journal_mode=WAL;\", ct)",
        "ExecuteSqlRawAsync(\"PRAGMA journal_mode=DELETE;\", ct)"
    ];

    /// <summary>Busca la carpeta src subiendo desde la carpeta de la prueba hasta encontrar la solución.</summary>
    private static string CarpetaSrc()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "InvernaderoIoT.sln")))
        {
            carpeta = carpeta.Parent;
        }
        Assert.NotNull(carpeta);
        return Path.Combine(carpeta.FullName, "src");
    }

    [Fact]
    public void ElCodigoNoUsaSqlEscritoAMano_RNF13()
    {
        var hallazgos = new List<string>();
        foreach (var archivo in Directory.EnumerateFiles(CarpetaSrc(), "*.cs", SearchOption.AllDirectories))
        {
            var ruta = archivo.Replace('\\', '/');
            if (ruta.Contains("/bin/") || ruta.Contains("/obj/") || ruta.Contains("/Migraciones/"))
            {
                continue; // las migraciones las genera EF Core
            }

            var lineas = File.ReadAllLines(archivo);
            for (var i = 0; i < lineas.Length; i++)
            {
                if (SqlCrudo.IsMatch(lineas[i]) && !ExcepcionesPermitidas.Any(lineas[i].Contains))
                {
                    hallazgos.Add($"{Path.GetFileName(archivo)}:{i + 1}: {lineas[i].Trim()}");
                }
            }
        }

        Assert.True(hallazgos.Count == 0, "Se encontró SQL escrito a mano:\n" + string.Join("\n", hallazgos));
    }
}
