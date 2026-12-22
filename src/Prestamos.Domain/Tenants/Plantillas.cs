using Prestamos.Domain.Common;
using Prestamos.Domain.Plantillas;

namespace Prestamos.Domain.Tenants;

public enum TipoMensaje
{
    ProximoAVencer,
    VenceHoy,
    Vencido,
}

public sealed class PlantillaMensaje : EntidadDeTenant
{
    public const int ContenidoMaximo = 1000;

    private PlantillaMensaje()
    {
    }

    public PlantillaMensaje(TipoMensaje tipo)
    {
        Tipo = tipo;
        Contenido = PorDefecto(tipo);
    }

    public TipoMensaje Tipo { get; private set; }

    public string Contenido { get; private set; } = string.Empty;

    public bool EsPredeterminada => Contenido == PorDefecto(Tipo);

    public void Cambiar(string contenido)
    {
        if (string.IsNullOrWhiteSpace(contenido) || contenido.Length > ContenidoMaximo
            || Marcadores.Desconocidos(contenido, Marcadores.Mensaje).Any())
        {
            throw new DomainException("plantilla_invalida", "La plantilla del mensaje no es válida.");
        }

        Contenido = contenido.Trim();
    }

    public void Restaurar() => Contenido = PorDefecto(Tipo);

    /// <summary>"Vencido", "Vence hoy" o "Próximo a vencer" según la fecha de la cuota (D-F18).</summary>
    public static TipoMensaje TipoPara(DateOnly vencimiento, DateOnly hoy) =>
        vencimiento < hoy ? TipoMensaje.Vencido : vencimiento == hoy ? TipoMensaje.VenceHoy : TipoMensaje.ProximoAVencer;

    public static string PorDefecto(TipoMensaje tipo) => tipo switch
    {
        TipoMensaje.ProximoAVencer =>
            "Hola {{Cliente.Nombre}}, te recuerdo que el {{Cuota.Fecha}} vence tu cuota {{Cuota.Numero}} de {{Prestamo.NumeroCuotas}} por S/ {{Cuota.Saldo}}. ¡Gracias!",
        TipoMensaje.VenceHoy =>
            "Hola {{Cliente.Nombre}}, hoy vence tu cuota {{Cuota.Numero}} de {{Prestamo.NumeroCuotas}} por S/ {{Cuota.Saldo}}. ¡Gracias!",
        _ =>
            "Hola {{Cliente.Nombre}}, tu cuota del {{Cuota.Fecha}} por S/ {{Cuota.Saldo}} tiene {{DiasAtraso}} día(s) de atraso. Por favor, coordinemos el pago. Saldo total: S/ {{Prestamo.SaldoTotal}}.",
    };
}

public sealed class PlantillaContrato : EntidadDeTenant
{
    public const int ContenidoMaximo = 20_000;

    private PlantillaContrato()
    {
    }

    public PlantillaContrato(int version, string contenido)
    {
        if (string.IsNullOrWhiteSpace(contenido) || contenido.Length > ContenidoMaximo
            || Marcadores.Desconocidos(contenido, Marcadores.NombresContrato).Any()
            || Marcadores.Veces(contenido, Marcadores.Cronograma) > Marcadores.CronogramaMaximo)
        {
            throw new DomainException("plantilla_invalida", "La plantilla del contrato no es válida.");
        }

        Version = version;
        Contenido = contenido;
    }

    public int Version { get; private set; }

    public string Contenido { get; private set; } = string.Empty;

    public bool Activa { get; private set; } = true;

    public void Desactivar() => Activa = false;

    public const string Predeterminada = """
        # CONTRATO DE PRÉSTAMO DE DINERO

        Conste por el presente documento el préstamo que celebran **{{Prestamista.Nombre}}**, con DNI {{Prestamista.DNI}}, en adelante EL PRESTAMISTA, y **{{Cliente.Nombre}}**, con DNI {{Cliente.DNI}} y domicilio en {{Cliente.Direccion}}, en adelante EL PRESTATARIO.

        ## Primero: monto

        EL PRESTAMISTA entrega a EL PRESTATARIO la suma de **S/ {{Prestamo.Capital}}** ({{Prestamo.CapitalEnLetras}}) el {{Prestamo.FechaEntrega}}.

        ## Segundo: devolución

        EL PRESTATARIO devolverá un total de **S/ {{Prestamo.Total}}** (tasa: {{Prestamo.TasaInteres}}) en {{Prestamo.NumeroCuotas}} cuota(s) de modalidad {{Prestamo.Modalidad}}, de S/ {{Prestamo.MontoCuota}} cada una, desde el {{Prestamo.FechaPrimeraCuota}} hasta el {{Prestamo.FechaUltimaCuota}}.

        ## Tercero: cronograma

        {{Cronograma}}

        ---

        Firmado el {{Fecha.Hoy}}.

        _______________________
        EL PRESTAMISTA

        _______________________
        EL PRESTATARIO
        """;
}

/// <summary>Token de solo lectura del resumen diario. Solo se guarda su hash.</summary>
public sealed class TokenApi : EntidadDeTenant
{
    private TokenApi()
    {
    }

    public TokenApi(string nombre, string prefijo, string hash)
    {
        Nombre = nombre.Trim();
        Prefijo = prefijo;
        Hash = hash;
    }

    public string Nombre { get; private set; } = string.Empty;

    public string Prefijo { get; private set; } = string.Empty;

    public string Hash { get; private set; } = string.Empty;

    public DateTimeOffset? UltimoUsoEn { get; private set; }

    public DateTimeOffset? RevocadoEn { get; private set; }

    public void Usado(DateTimeOffset cuando) => UltimoUsoEn = cuando;

    public void Revocar(DateTimeOffset cuando) => RevocadoEn ??= cuando;
}
