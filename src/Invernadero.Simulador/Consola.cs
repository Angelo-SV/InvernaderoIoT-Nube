namespace Invernadero.Simulador;

/// <summary>Escritura en consola con colores. Un candado evita que dos hilos mezclen líneas.</summary>
public static class Consola
{
    private static readonly object Candado = new();

    public static void Linea(string texto) => Escribir(texto, null);

    public static void Info(string texto) => Escribir(texto, ConsoleColor.Cyan);

    public static void Advertencia(string texto) => Escribir(texto, ConsoleColor.Yellow);

    private static void Escribir(string texto, ConsoleColor? color)
    {
        lock (Candado)
        {
            if (color is not null)
            {
                Console.ForegroundColor = color.Value;
            }
            Console.WriteLine(texto);
            Console.ResetColor();
        }
    }
}
