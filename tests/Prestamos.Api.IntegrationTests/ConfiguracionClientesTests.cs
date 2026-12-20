using System.Net;
using System.Text.Json;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class ConfiguracionTests(ApiFixture fixture)
{
    [Fact]
    public async Task El_tenant_nuevo_nace_con_los_valores_por_defecto()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory, "Mi Negocio");

        var c = (await s.Get("/api/v1/configuracion")).Ok();

        c["nombreNegocio"].GetString().Should().Be("Mi Negocio");
        c["tasasDisponibles"].EnumerateArray().Select(x => x.GetDecimal()).Should().Equal(0.10m, 0.15m, 0.20m);
        c["pasoRedondeo"].GetDecimal().Should().Be(0.01m);
        c["zonaHoraria"].GetString().Should().Be("America/Lima");
        c["periodoProrrogaFechaLibreMeses"].GetInt32().Should().Be(1);
        c["diasAvisoPrevio"].GetInt32().Should().Be(1);
        c["prestamistaNombre"].ValueKind.Should().Be(JsonValueKind.Null);

        var plantillas = (await s.Get("/api/v1/plantillas-mensaje")).Ok();
        plantillas.Json.EnumerateArray().Select(p => p.GetProperty("tipo").GetString())
            .Should().Equal("ProximoAVencer", "VenceHoy", "Vencido");
        plantillas.Json.EnumerateArray().Should().OnlyContain(p => p.GetProperty("esPredeterminada").GetBoolean());
    }

    [Fact]
    public async Task Se_actualiza_la_configuracion_y_no_altera_prestamos_existentes()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 10));

        var actual = (await s.Get("/api/v1/configuracion")).Ok().Json;
        var cambio = (await s.Put("/api/v1/configuracion", new
        {
            nombreNegocio = "Nuevo Nombre",
            tasasDisponibles = new[] { 0.25m, 0.15m },
            pasoRedondeo = 1.00m,
            zonaHoraria = "America/Bogota",
            periodoProrrogaFechaLibreMeses = 2,
            diasAvisoPrevio = 3,
            prestamistaNombre = "Prestamista Demo",
            prestamistaDni = "12345678",
            prestamistaDireccion = "Av. Ficticia 1",
        })).Ok();

        cambio["tasasDisponibles"].EnumerateArray().Select(x => x.GetDecimal()).Should().Equal(0.15m, 0.25m);
        cambio["nombreNegocio"].GetString().Should().Be("Nuevo Nombre");
        var releido = (await s.Get("/api/v1/configuracion")).Ok();
        releido["pasoRedondeo"].GetDecimal().Should().Be(1.00m);
        releido["zonaHoraria"].GetString().Should().Be("America/Bogota");
        (await s.DetalleAsync(prestamo.GetProperty("id").GetGuid()))
            .GetProperty("tasaInteres").GetDecimal().Should().Be(0.15m);
        (await s.DetalleAsync(prestamo.GetProperty("id").GetGuid()))
            .GetProperty("pasoRedondeo").GetDecimal().Should().Be(0.01m, "se guarda el paso de cuando se creó");
        _ = actual;

        var tasaVieja = await s.Post("/api/v1/prestamos/vista-previa", Diario(1000m, 10, tasa: 0.10m));
        tasaVieja.Falla(HttpStatusCode.UnprocessableEntity, "tasa_no_disponible");
    }

    [Fact]
    public async Task Rechaza_configuracion_no_valida_con_errores_por_campo()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var r = (await s.Put("/api/v1/configuracion", new
        {
            nombreNegocio = "x",
            tasasDisponibles = new decimal[] { },
            pasoRedondeo = 0.25m,
            zonaHoraria = "Marte/Base",
            periodoProrrogaFechaLibreMeses = 0,
            diasAvisoPrevio = 40,
            prestamistaDni = "123",
        })).Falla(HttpStatusCode.BadRequest, "validacion");

        var errores = r["errors"].EnumerateObject().Select(p => p.Name).ToList();
        errores.Should().Contain(["nombreNegocio", "tasasDisponibles", "pasoRedondeo", "zonaHoraria",
            "periodoProrrogaFechaLibreMeses", "diasAvisoPrevio", "prestamistaDni"]);
    }

    [Fact]
    public async Task Las_plantillas_de_mensaje_se_editan_validan_y_restauran()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var editada = (await s.Put("/api/v1/plantillas-mensaje/VenceHoy", new { contenido = "Hola {{Cliente.Nombre}}, hoy toca S/ {{Cuota.Saldo}}" })).Ok();
        editada["esPredeterminada"].GetBoolean().Should().BeFalse();

        (await s.Put("/api/v1/plantillas-mensaje/VenceHoy", new { contenido = "Hola {{Otro}}" }))
            .Falla(HttpStatusCode.BadRequest, "validacion")["errors"].TryGetProperty("contenido", out _).Should().BeTrue();
        (await s.Put("/api/v1/plantillas-mensaje/VenceHoy", new { contenido = "" })).Estado.Should().Be(HttpStatusCode.BadRequest);
        (await s.Put("/api/v1/plantillas-mensaje/Inexistente", new { contenido = "x" })).Estado.Should().Be(HttpStatusCode.BadRequest);

        var restaurada = (await s.Post("/api/v1/plantillas-mensaje/VenceHoy/restaurar")).Ok();
        restaurada["esPredeterminada"].GetBoolean().Should().BeTrue();
        restaurada["contenido"].GetString().Should().StartWith("Hola {{Cliente.Nombre}}, hoy vence");
    }
}

[Collection("api")]
public class ClientesTests(ApiFixture fixture)
{
    [Fact]
    public async Task Crea_actualiza_y_obtiene_un_cliente_con_telefono_normalizado()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var creado = (await s.Post("/api/v1/clientes", ClienteBody(DniNuevo(), "+51 900-000-123", "María"))).Ok(HttpStatusCode.Created);
        creado["telefono"].GetString().Should().Be("51900000123");
        creado["nombreCompleto"].GetString().Should().Be("María Prueba Demo");
        creado["activo"].GetBoolean().Should().BeTrue();
        creado["creadoEn"].GetString().Should().EndWith("Z");

        var id = creado["id"].GetGuid();
        var editado = (await s.Put($"/api/v1/clientes/{id}", ClienteBody(creado["dni"].GetString()!, "900000999", "María José"))).Ok();
        editado["telefono"].GetString().Should().Be("51900000999");

        var detalle = (await s.Get($"/api/v1/clientes/{id}")).Ok();
        detalle["nombres"].GetString().Should().Be("María José");
        detalle["totales"].GetProperty("prestamosTotales").GetInt32().Should().Be(0);
        detalle["prestamos"].GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Valida_dni_telefono_y_obligatorios()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var r = (await s.Post("/api/v1/clientes", new { nombres = "", apellidos = "", dni = "123", telefono = "12345" }))
            .Falla(HttpStatusCode.BadRequest, "validacion");

        r["errors"].EnumerateObject().Select(p => p.Name).Should().Contain(["nombres", "apellidos", "dni", "telefono"]);
        (await s.Post("/api/v1/clientes", ClienteBody(DniNuevo(), "800000000"))).Estado.Should().Be(HttpStatusCode.BadRequest);
        (await s.Post("/api/v1/clientes", ClienteBody(null!, "900000001"))).Ok(HttpStatusCode.Created);
    }

    [Fact]
    public async Task El_dni_es_unico_por_tenant_y_no_entre_tenants()
    {
        var a = await Sesion.NuevaAsync(fixture.Factory);
        var b = await Sesion.NuevaAsync(fixture.Factory);
        var dni = DniNuevo();
        await a.ClienteAsync(dni);

        (await a.Post("/api/v1/clientes", ClienteBody(dni))).Falla(HttpStatusCode.Conflict, "dni_duplicado");
        (await b.Post("/api/v1/clientes", ClienteBody(dni))).Ok(HttpStatusCode.Created);

        var otro = await a.ClienteAsync();
        (await a.Put($"/api/v1/clientes/{otro}", ClienteBody(dni))).Falla(HttpStatusCode.Conflict, "dni_duplicado");
        (await a.Put($"/api/v1/clientes/{otro}", ClienteBody(DniNuevo()))).Ok();
    }

    [Fact]
    public async Task Busca_por_nombre_sin_tildes_dni_y_telefono_con_paginacion()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var dni = DniNuevo();
        await s.Post("/api/v1/clientes", ClienteBody(dni, "900111222", "José Ñandú"));
        await s.Post("/api/v1/clientes", ClienteBody(DniNuevo(), "900333444", "Zoe"));
        await s.Post("/api/v1/clientes", ClienteBody(DniNuevo(), "900555666", "Zeta"));

        async Task<string[]> Buscar(object cuerpo) =>
            [.. (await s.Post("/api/v1/clientes/buscar", cuerpo)).Ok()["items"].EnumerateArray().Select(x => x.GetProperty("nombres").GetString()!)];

        (await Buscar(new { texto = "jose nandu" })).Should().Equal("José Ñandú");
        (await Buscar(new { texto = dni })).Should().Equal("José Ñandú");
        (await Buscar(new { texto = "900 333-444" })).Should().Equal("Zoe");
        (await Buscar(new { texto = "+51900555666" })).Should().Equal("Zeta");
        (await Buscar(new { texto = "" })).Should().HaveCount(3);
        (await Buscar(new { })).Should().HaveCount(3);
        (await Buscar(new { texto = "inexistente" })).Should().BeEmpty();

        var pagina = (await s.Post("/api/v1/clientes/buscar", new { page = 2, pageSize = 2 })).Ok();
        pagina["items"].GetArrayLength().Should().Be(1);
        pagina["total"].GetInt32().Should().Be(3);
        pagina["page"].GetInt32().Should().Be(2);
        (await s.Post("/api/v1/clientes/buscar", new { pageSize = 101 })).Estado.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Desactivar_y_activar_no_borra_y_bloquea_prestamos_nuevos()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var id = await s.ClienteAsync();
        await s.PrestamoAsync(id, Diario(500m, 5));

        (await s.Post($"/api/v1/clientes/{id}/desactivar")).Ok()["activo"].GetBoolean().Should().BeFalse();

        var cuerpo = new Dictionary<string, object?> { ["clienteId"] = id };
        foreach (var p in JsonSerializer.SerializeToElement(Diario(500m, 5)).EnumerateObject())
        {
            cuerpo[p.Name] = p.Value;
        }

        (await s.Post("/api/v1/prestamos", cuerpo)).Falla(HttpStatusCode.UnprocessableEntity, "cliente_inactivo");
        (await s.Post("/api/v1/clientes/buscar", new { activo = false })).Ok()["total"].GetInt32().Should().Be(1);
        (await s.Post("/api/v1/clientes/buscar", new { activo = true })).Ok()["total"].GetInt32().Should().Be(0);
        (await s.Delete($"/api/v1/clientes/{id}")).Estado.Should().Be(HttpStatusCode.MethodNotAllowed);

        (await s.Post($"/api/v1/clientes/{id}/activar")).Ok()["activo"].GetBoolean().Should().BeTrue();
        var detalle = (await s.Get($"/api/v1/clientes/{id}")).Ok();
        detalle["totales"].GetProperty("prestamosVigentes").GetInt32().Should().Be(1);
        detalle["totales"].GetProperty("capitalPendiente").GetDecimal().Should().Be(500m);
        detalle["prestamos"].GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task El_resumen_del_cliente_muestra_saldo_y_atraso()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var id = await s.ClienteAsync();
        await s.PrestamoAsync(id, Diario(1000m, 10, entregaHaceDias: 3, tasa: null));

        var fila = (await s.Post("/api/v1/clientes/buscar", new { })).Ok()["items"][0];

        fila.GetProperty("prestamosVigentes").GetInt32().Should().Be(1);
        fila.GetProperty("saldoPendiente").GetDecimal().Should().Be(1000m);
        fila.GetProperty("estaAtrasado").GetBoolean().Should().BeTrue();
    }
}
