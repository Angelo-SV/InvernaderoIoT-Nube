using System.Globalization;
using Microsoft.AspNetCore.Mvc;

namespace Invernadero.Web.Configuracion;

/// <summary>
/// Idioma de la aplicación (RNF-02): cultura es-CR con PUNTO decimal y mensajes de validación
/// del framework en español.
/// </summary>
public static class CulturaYMensajes
{
    /// <summary>
    /// es-CR usa coma decimal, pero los campos numéricos del navegador envían punto ("18.5").
    /// Para que el valor se lea bien al guardar, se usa punto decimal en toda la aplicación.
    /// </summary>
    public static CultureInfo CrearCultura()
    {
        var cultura = (CultureInfo)CultureInfo.GetCultureInfo("es-CR").Clone();
        cultura.NumberFormat.NumberDecimalSeparator = ".";
        cultura.NumberFormat.NumberGroupSeparator = ",";
        cultura.NumberFormat.CurrencyDecimalSeparator = ".";
        cultura.NumberFormat.PercentDecimalSeparator = ".";
        return cultura;
    }

    /// <summary>Traduce los mensajes que genera el enlace de modelos cuando un valor no se puede leer.</summary>
    public static void TraducirMensajes(MvcOptions opciones)
    {
        var m = opciones.ModelBindingMessageProvider;
        m.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"El valor '{valor}' no es válido para {campo}.");
        m.SetMissingBindRequiredValueAccessor(campo => $"Falta el valor de {campo}.");
        m.SetMissingKeyOrValueAccessor(() => "El valor es obligatorio.");
        m.SetMissingRequestBodyRequiredValueAccessor(() => "Faltan los datos de la solicitud.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor no es válido.");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "El valor debe ser un número.");
        m.SetUnknownValueIsInvalidAccessor(campo => $"El valor de {campo} no es válido.");
        m.SetValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
        m.SetValueMustBeANumberAccessor(campo => $"El campo {campo} debe ser un número.");
        m.SetValueMustNotBeNullAccessor(valor => $"El campo no puede quedar vacío.");

        // Los [Required] se escriben a mano con mensaje en español; no se agregan automáticamente.
        opciones.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    }
}
