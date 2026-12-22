using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Clientes;
using Prestamos.Application.Configuracion;
using Prestamos.Application.Contratos;
using Prestamos.Application.Dtos;
using Prestamos.Application.Pagos;
using Prestamos.Application.Prestamos;
using Prestamos.Application.Tablero;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Tests;

/// <summary>Validadores de entrada (backlog T30-T39). No hay handlers ni repositorios: solo la validación.</summary>
public class ValidadoresTests
{
    // 03:00 UTC del 21/12 es todavía el 20/12 en Lima.
    private static readonly DateOnly Hoy = new(2026, 12, 20);

    private static async Task<IReadOnlyCollection<string>> CamposInvalidos<T>(T peticion)
    {
        var services = new ServiceCollection().AddApplication();
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 12, 21, 3, 0, 0, TimeSpan.Zero)));
        services.AddSingleton<IConfiguracionRepositorio, ConfiguracionFija>();
        await using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        var validadores = scope.ServiceProvider.GetServices<IValidator<T>>().ToList();
        validadores.Should().NotBeEmpty($"{typeof(T).Name} debe tener validador");
        var campos = new List<string>();
        foreach (var v in validadores)
        {
            campos.AddRange((await v.ValidateAsync(peticion)).Errors.Select(e => e.PropertyName));
        }

        return [.. campos.Distinct()];
    }

    private static VistaPreviaCronogramaQuery Diario() => new()
    {
        Capital = 1000m,
        TipoInteres = TipoInteres.Tasa,
        TasaInteres = 0.15m,
        Modalidad = Modalidad.Diario,
        NumeroCuotas = 30,
        FechaEntrega = Hoy,
    };

    [Fact]
    public async Task Condiciones_validas_pasan() => (await CamposInvalidos(Diario())).Should().BeEmpty();

    [Fact]
    public async Task La_fecha_de_entrega_usa_el_hoy_de_la_zona_del_tenant()
    {
        // El 21/12 ya es "mañana" en Lima aunque en UTC sea hoy (D-F13).
        (await CamposInvalidos(Diario() with { FechaEntrega = Hoy.AddDays(1) })).Should().Equal("FechaEntrega");
        (await CamposInvalidos(Diario() with { FechaEntrega = default })).Should().Equal("FechaEntrega");
    }

    public static TheoryData<string, Func<VistaPreviaCronogramaQuery, VistaPreviaCronogramaQuery>> CondicionesMalas => new()
    {
        { "Capital", c => c with { Capital = 0m } },
        { "Capital", c => c with { Capital = 10_000_000.01m } },
        { "Capital", c => c with { Capital = 10.001m } },
        { "TipoInteres", c => c with { TipoInteres = null } },
        { "Modalidad", c => c with { Modalidad = null } },
        { "TasaInteres", c => c with { TasaInteres = null } },
        { "TotalManual", c => c with { TipoInteres = TipoInteres.Manual, TasaInteres = null, TotalManual = 999.99m } },
        { "TotalManual", c => c with { TipoInteres = TipoInteres.Manual, TasaInteres = null } },
        { "MontoCuotaManual", c => c with { MontoCuotaManual = 10m } },
        { "NumeroCuotas", c => c with { NumeroCuotas = 0 } },
        { "NumeroCuotas", c => c with { NumeroCuotas = 731 } },
        { "NumeroCuotas", c => c with { Modalidad = Modalidad.FechaLibre, NumeroCuotas = 2, FechaPrimeraCuota = Hoy.AddDays(1) } },
        { "FechaPrimeraCuota", c => c with { Modalidad = Modalidad.FechaLibre, NumeroCuotas = 1 } },
        { "FechaPrimeraCuota", c => c with { Modalidad = Modalidad.FechaLibre, NumeroCuotas = 1, FechaPrimeraCuota = Hoy } },
        { "FechaPrimeraCuota", c => c with { FechaPrimeraCuota = Hoy.AddDays(-1) } },
        { "ReglaMensual", c => c with { Modalidad = Modalidad.Mensual } },
        { "DiaPagoMensual", c => c with { Modalidad = Modalidad.Mensual, ReglaMensual = ReglaMensual.DiaFijo } },
        { "DiaPagoMensual", c => c with { Modalidad = Modalidad.Mensual, ReglaMensual = ReglaMensual.DiaFijo, DiaPagoMensual = 32 } },
        {
            "FechaPrimeraCuota",
            c => c with { Modalidad = Modalidad.Mensual, ReglaMensual = ReglaMensual.DiaFijo, DiaPagoMensual = 1, FechaPrimeraCuota = Hoy }
        },
        { "Notas", c => c with { Notas = new string('n', 1001) } },
    };

    [Theory]
    [MemberData(nameof(CondicionesMalas))]
    public async Task Condiciones_no_validas_senalan_el_campo(string campo, Func<VistaPreviaCronogramaQuery, VistaPreviaCronogramaQuery> cambio) =>
        (await CamposInvalidos(cambio(Diario()))).Should().Equal(campo);

    [Fact]
    public async Task Crear_prestamo_exige_cliente() =>
        (await CamposInvalidos(new CrearPrestamoCommand
        {
            Capital = 100m,
            TipoInteres = TipoInteres.SinInteres,
            Modalidad = Modalidad.Diario,
            NumeroCuotas = 2,
            FechaEntrega = Hoy,
        })).Should().Equal("ClienteId");

    [Theory]
    [InlineData("12345678", "987 654 321", true)]
    [InlineData(null, "+51 987-654-321", true)]
    [InlineData("1234567", "987654321", false)]
    [InlineData("1234567a", "987654321", false)]
    [InlineData(null, "812345678", false)]
    [InlineData(null, "", false)]
    public async Task Cliente_valida_dni_y_telefono(string? dni, string telefono, bool valido)
    {
        var datos = new ClienteInput { Nombres = "Ana", Apellidos = "Ficticia", Dni = dni, Telefono = telefono };

        (await CamposInvalidos(new CrearClienteCommand(datos))).Count.Should().Be(valido ? 0 : 1);
    }

    [Fact]
    public async Task Cliente_exige_nombres_y_apellidos_y_limita_longitudes()
    {
        var datos = new ClienteInput
        {
            Nombres = " ",
            Apellidos = new string('a', 101),
            Telefono = "987654321",
            Direccion = new string('d', 251),
            Referencia = new string('r', 251),
            Notas = new string('n', 1001),
        };

        (await CamposInvalidos(new ActualizarClienteCommand(Guid.NewGuid(), datos))).Should()
            .BeEquivalentTo("Datos.Nombres", "Datos.Apellidos", "Datos.Direccion", "Datos.Referencia", "Datos.Notas");
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, 101)]
    [InlineData(1, 0)]
    public async Task La_paginacion_esta_acotada(int page, int? pageSize) =>
        (await CamposInvalidos(new BuscarClientesQuery(null, null, page, pageSize))).Should().NotBeEmpty();

    [Fact]
    public async Task La_configuracion_rechaza_cada_campo_fuera_de_rango()
    {
        var mala = new ConfiguracionDto
        {
            NombreNegocio = "x",
            TasasDisponibles = [0m],
            PasoRedondeo = 0.25m,
            ZonaHoraria = "Marte/Base",
            PeriodoProrrogaFechaLibreMeses = 13,
            DiasAvisoPrevio = 31,
            PrestamistaNombre = new string('n', 151),
            PrestamistaDni = "123",
            PrestamistaDireccion = new string('d', 251),
        };

        var campos = await CamposInvalidos(new ActualizarConfiguracionCommand(mala));

        campos.Should().BeEquivalentTo(
            "Datos.NombreNegocio", "Datos.TasasDisponibles[0]", "Datos.PasoRedondeo", "Datos.ZonaHoraria",
            "Datos.PeriodoProrrogaFechaLibreMeses", "Datos.DiasAvisoPrevio", "Datos.PrestamistaNombre",
            "Datos.PrestamistaDni", "Datos.PrestamistaDireccion");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Hola {{Cliente.DNI}}")]
    public async Task Las_plantillas_de_mensaje_rechazan_vacio_y_marcadores_desconocidos(string contenido) =>
        (await CamposInvalidos(new CambiarPlantillaMensajeCommand(TipoMensaje.Vencido, contenido))).Should().Equal("Contenido");

    [Theory]
    [InlineData("")]
    [InlineData("{{Marcador.Inventado}}")]
    [InlineData("Ver: {{Cronograma}}")]
    public async Task La_plantilla_de_contrato_se_valida(string contenido)
    {
        (await CamposInvalidos(new GuardarPlantillaContratoCommand(contenido))).Should().Equal("Contenido");
        (await CamposInvalidos(new VistaPreviaPlantillaContratoQuery(contenido))).Should().Equal("Contenido");
    }

    [Fact]
    public async Task Las_operaciones_de_dinero_exigen_clave_version_y_montos_validos()
    {
        (await CamposInvalidos(new RegistrarPagoCommand(Guid.NewGuid(), Guid.Empty, "", 0m, default, null, new string('n', 501))))
            .Should().BeEquivalentTo("IdempotencyKey", "Version", "Monto", "FechaPago", "Medio", "Nota");
        (await CamposInvalidos(new RegistrarPagoCommand(
            Guid.NewGuid(), Guid.NewGuid(), "v", 1m, Hoy, MedioPago.LiquidacionRenovacion, null))).Should().Equal("Medio");
        (await CamposInvalidos(new VistaPreviaPagoQuery(Guid.NewGuid(), 1.001m))).Should().Equal("Monto");
        (await CamposInvalidos(new AnularPagoCommand(Guid.NewGuid(), Guid.NewGuid(), "no", "v"))).Should().Equal("Motivo");
        (await CamposInvalidos(new AnularPrestamoCommand(Guid.NewGuid(), "", ""))).Should().BeEquivalentTo("Motivo", "Version");
        (await CamposInvalidos(new CorregirFechaCommand(Guid.NewGuid(), Guid.NewGuid(), default, "", "")))
            .Should().BeEquivalentTo("NuevaFecha", "Motivo", "Version");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(31)]
    public async Task El_resumen_diario_acota_los_dias(int dias) =>
        (await CamposInvalidos(new ObtenerResumenDiarioQuery(dias))).Should().Equal("Dias");

    [Fact]
    public async Task El_token_de_api_exige_nombre()
    {
        (await CamposInvalidos(new CrearTokenCommand(" "))).Should().Equal("Nombre");
        (await CamposInvalidos(new CrearTokenCommand(new string('n', 101)))).Should().Equal("Nombre");
    }

    private sealed class ConfiguracionFija : IConfiguracionRepositorio
    {
        public Task<ConfiguracionTenant> ObtenerAsync(CancellationToken ct) => Task.FromResult(new ConfiguracionTenant());

        public Task<Tenant> ObtenerTenantAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<PlantillaMensaje>> PlantillasMensajeAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<PlantillaContrato> PlantillaContratoActivaAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<PlantillaContrato>> VersionesContratoAsync(CancellationToken ct) => throw new NotSupportedException();

        public void AgregarPlantillaContrato(PlantillaContrato plantilla) => throw new NotSupportedException();

        public Task<IReadOnlyList<TokenApi>> TokensAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<TokenApi?> ObtenerTokenAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();

        public void AgregarToken(TokenApi token) => throw new NotSupportedException();
    }
}
