using Prestamos.Domain.Auditoria;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Common;
using Prestamos.Domain.Plantillas;
using Prestamos.Domain.Tenants;
using static Prestamos.Domain.Tests.Fabrica;

namespace Prestamos.Domain.Tests;

public class CatalogoTests
{
    private static readonly DatosCliente Datos = new("Ana", "Prueba", "00000001", "+51 900-000-001", " ", null, null);

    [Theory]
    [InlineData("900000001", "51900000001")]
    [InlineData("51900000001", "51900000001")]
    [InlineData("+51 900 000 001", "51900000001")]
    [InlineData("800000001", null)]
    [InlineData("90000000a", null)]
    [InlineData("9000", null)]
    [InlineData("", null)]
    public void El_telefono_se_normaliza(string entrada, string? esperado) =>
        Telefono.Normalizar(entrada).Should().Be(esperado);

    [Fact]
    public void El_cliente_guarda_datos_limpios_y_se_desactiva()
    {
        var cliente = new Cliente(Datos);

        cliente.NombreCompleto.Should().Be("Ana Prueba");
        cliente.Telefono.Should().Be("51900000001");
        cliente.Direccion.Should().BeNull();
        cliente.Desactivar();
        cliente.Invoking(c => c.ExigirActivo()).Should().Throw<DomainException>().Which.Codigo.Should().Be("cliente_inactivo");
        cliente.Activar();
        cliente.ExigirActivo();
    }

    [Theory]
    [InlineData("", "00000001", "900000001")]
    [InlineData("Ana", "123", "900000001")]
    [InlineData("Ana", null, "123")]
    public void El_cliente_rechaza_datos_no_validos(string nombres, string? dni, string telefono)
    {
        var accion = () => new Cliente(Datos with { Nombres = nombres, Dni = dni, Telefono = telefono });

        accion.Should().Throw<DomainException>().Which.Codigo.Should().Be("cliente_invalido");
    }

    private static readonly DatosConfiguracion Config =
        new([0.20m, 0.10m, 0.10m], 0.50m, "America/Lima", 2, 3, "Prestamista", "00000002", null);

    [Fact]
    public void La_configuracion_ordena_las_tasas()
    {
        var c = new ConfiguracionTenant();
        c.TasasDisponibles.Should().Equal(0.10m, 0.15m, 0.20m);

        c.Actualizar(Config);

        c.TasasDisponibles.Should().Equal(0.10m, 0.20m);
        c.PasoRedondeo.Should().Be(0.50m);
        c.ExigirTasa(0.2m);
        c.Invoking(x => x.ExigirTasa(0.15m)).Should().Throw<DomainException>().Which.Codigo.Should().Be("tasa_no_disponible");
    }

    public static TheoryData<DatosConfiguracion> ConfiguracionesNoValidas => new()
    {
        Config with { TasasDisponibles = [] },
        Config with { TasasDisponibles = [0m] },
        Config with { PasoRedondeo = 0.2m },
        Config with { ZonaHoraria = "Marte/Base" },
        Config with { PeriodoProrrogaFechaLibreMeses = 0 },
        Config with { DiasAvisoPrevio = 31 },
    };

    [Theory]
    [MemberData(nameof(ConfiguracionesNoValidas))]
    public void La_configuracion_no_valida_se_rechaza(DatosConfiguracion datos) =>
        new ConfiguracionTenant().Invoking(c => c.Actualizar(datos)).Should().Throw<DomainException>();

    [Fact]
    public void Las_plantillas_de_mensaje_se_editan_y_restauran()
    {
        foreach (var tipo in Enum.GetValues<TipoMensaje>())
        {
            var p = new PlantillaMensaje(tipo);
            p.EsPredeterminada.Should().BeTrue();
            p.Cambiar("Hola {{Cliente.Nombre}}");
            p.EsPredeterminada.Should().BeFalse();
            p.Restaurar();
            p.EsPredeterminada.Should().BeTrue();
            p.Invoking(x => x.Cambiar("{{Otro}}")).Should().Throw<DomainException>();
        }

        PlantillaMensaje.TipoPara(Hoy.AddDays(-1), Hoy).Should().Be(TipoMensaje.Vencido);
        PlantillaMensaje.TipoPara(Hoy, Hoy).Should().Be(TipoMensaje.VenceHoy);
        PlantillaMensaje.TipoPara(Hoy.AddDays(1), Hoy).Should().Be(TipoMensaje.ProximoAVencer);
    }

    [Fact]
    public void La_plantilla_de_contrato_predeterminada_es_valida()
    {
        var p = new PlantillaContrato(1, PlantillaContrato.Predeterminada);
        p.Activa.Should().BeTrue();
        p.Desactivar();
        p.Activa.Should().BeFalse();
        var accion = () => new PlantillaContrato(2, "{{NoExiste}}");
        accion.Should().Throw<DomainException>();
    }

    [Fact]
    public void Los_marcadores_se_sustituyen_en_una_sola_pasada()
    {
        var valores = new Dictionary<string, string> { ["A"] = "{{B}}", ["B"] = "x" };

        Marcadores.Reemplazar("{{A}} {{ B }} {{C}}", valores).Should().Be("{{B}} x {{C}}");
    }

    [Theory]
    [InlineData(0, "CERO CON 00/100 SOLES")]
    [InlineData(1000, "MIL CON 00/100 SOLES")]
    [InlineData(1150.50, "MIL CIENTO CINCUENTA CON 50/100 SOLES")]
    [InlineData(100, "CIEN CON 00/100 SOLES")]
    [InlineData(21021, "VEINTIÚN MIL VEINTIÚN CON 00/100 SOLES")]
    [InlineData(549.05, "QUINIENTOS CUARENTA Y NUEVE CON 05/100 SOLES")]
    [InlineData(30, "TREINTA CON 00/100 SOLES")]
    [InlineData(1000000, "UN MILLÓN CON 00/100 DE SOLES")]
    [InlineData(2000300, "DOS MILLONES TRESCIENTOS CON 00/100 SOLES")]
    public void Importes_en_letras(double monto, string esperado) =>
        NumeroEnLetras.Soles((decimal)monto).Should().Be(esperado);

    [Fact]
    public void Dinero_redondea_de_forma_explicita()
    {
        new Dinero(1.005m).Redondeado().Valor.Should().Be(1.01m);
        new Dinero(38.3333m).TechoAlPaso(0.10m).Valor.Should().Be(38.40m);
        new Dinero(1234.5m).ToString().Should().Be("1,234.50");
    }

    [Fact]
    public void Token_y_auditoria()
    {
        var token = new TokenApi(" resumen ", "pst_abc", "hash");
        token.Usado(Ahora);
        token.Revocar(Ahora);
        token.Revocar(Ahora.AddDays(1));
        token.Nombre.Should().Be("resumen");
        token.UltimoUsoEn.Should().Be(Ahora);
        token.RevocadoEn.Should().Be(Ahora);

        new RegistroAuditoria("Creado", "Prestamo", Guid.Empty, null).Accion.Should().Be("Creado");
        var entidad = new Cliente(Datos);
        entidad.MarcarCreacion(Ahora, null);
        entidad.MarcarModificacion(Ahora, Guid.Empty);
        entidad.ModificadoPor.Should().Be(Guid.Empty);
    }
}
