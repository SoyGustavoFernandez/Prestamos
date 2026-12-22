using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Prestamos.Application.Abstractions;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Prestamos;
using Prestamos.Infrastructure.Persistence;
using Testcontainers.Azurite;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Datos semilla de desarrollo: se puede iniciar sesión y el tablero tiene datos.</summary>
public class SemillaTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task La_semilla_crea_dos_tenants_con_datos_completos_y_es_idempotente()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosSemilla"), semilla: true);
        foreach (var (correo, nombre) in new[] { (SembradorDemo.CorreoNorte, "Créditos Demo Norte"), (SembradorDemo.CorreoSur, "Préstamos Demo Sur") })
        {
            var http = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            var login = await http.PostAsJsonAsync("/api/v1/auth/login", new { email = correo, password = SembradorDemo.ClaveDemo });
            login.StatusCode.Should().Be(HttpStatusCode.OK, nombre);
            var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var s = new Sesion(http, correo, Guid.Empty);

            (await s.Post("/api/v1/clientes/buscar", new { pageSize = 100 })).Ok()["total"].GetInt32().Should().BeGreaterThanOrEqualTo(20);
            var prestamos = (await s.Get("/api/v1/prestamos?pageSize=100")).Ok();
            prestamos["total"].GetInt32().Should().BeGreaterThanOrEqualTo(15);
            var items = prestamos["items"].EnumerateArray().ToList();
            items.Select(i => i.GetProperty("modalidad").GetString()).Distinct().Should().BeEquivalentTo(["Diario", "Semanal", "Mensual", "FechaLibre"]);
            items.Select(i => i.GetProperty("estado").GetString()).Distinct().Should()
                .Contain(["Activo", "Prorrogado", "Cancelado", "Renovado", "Anulado"]);
            items.Should().Contain(i => i.GetProperty("estaAtrasado").GetBoolean());

            var tablero = (await s.Get("/api/v1/tablero")).Ok();
            tablero["vencidos"].GetArrayLength().Should().BeGreaterThan(0);
            tablero["hoy"].GetArrayLength().Should().BeGreaterThan(0);
            tablero["proximos"].GetArrayLength().Should().BeGreaterThan(0);
            tablero["totales"].GetProperty("capitalEnLaCalle").GetDecimal().Should().BeGreaterThan(0);

            var manual = items.Single(i => i.GetProperty("totalCuotas").GetInt32() == 12 && i.GetProperty("modalidad").GetString() == "Mensual");
            var detalle = (await s.Get($"/api/v1/prestamos/{manual.GetProperty("id").GetGuid()}")).Ok();
            detalle["total"].GetDecimal().Should().Be(6249.12m);
            detalle["cuotas"][0].GetProperty("monto").GetDecimal().Should().Be(520.76m);
        }

        // Una segunda ejecución no duplica nada.
        await using var scope = factory.Services.CreateAsyncScope();
        foreach (var sembrador in scope.ServiceProvider.GetServices<ISembradorDatos>())
        {
            await sembrador.SembrarAsync(CancellationToken.None);
        }

        var http2 = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var l = await http2.PostAsJsonAsync("/api/v1/auth/login", new { email = SembradorDemo.CorreoNorte, password = SembradorDemo.ClaveDemo });
        http2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await l.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString());
        var otra = new Sesion(http2, SembradorDemo.CorreoNorte, Guid.Empty);
        (await otra.Post("/api/v1/clientes/buscar", new { pageSize = 100 })).Ok()["total"].GetInt32().Should().Be(20);
    }

    [Fact]
    public async Task Los_dos_tenants_de_la_semilla_no_se_ven_entre_si()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosSemilla2"), semilla: true);
        async Task<Sesion> Entrar(string correo)
        {
            var http = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            var login = await http.PostAsJsonAsync("/api/v1/auth/login", new { email = correo, password = SembradorDemo.ClaveDemo });
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString());
            return new Sesion(http, correo, Guid.Empty);
        }

        var norte = await Entrar(SembradorDemo.CorreoNorte);
        var sur = await Entrar(SembradorDemo.CorreoSur);
        var idNorte = (await norte.Get("/api/v1/prestamos")).Ok()["items"][0].GetProperty("id").GetGuid();

        (await sur.Get($"/api/v1/prestamos/{idNorte}")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await norte.Get("/api/v1/configuracion")).Ok()["nombreNegocio"].GetString().Should().Be("Créditos Demo Norte");
        (await sur.Get("/api/v1/configuracion")).Ok()["nombreNegocio"].GetString().Should().Be("Préstamos Demo Sur");
    }
}

/// <summary>Sin paralelismo: la medición no debe competir con las demás colecciones ni con sus contenedores.</summary>
[CollectionDefinition("rendimiento", DisableParallelization = true)]
public sealed class RendimientoCollection : ICollectionFixture<ApiFixture>;

/// <summary>Rendimiento (RNF): el tablero con 1000 préstamos activos responde en menos de 1,5 s.</summary>
[Collection("rendimiento")]
public class RendimientoTests(ApiFixture fixture)
{
    [Fact]
    public async Task El_tablero_con_1000_prestamos_activos_responde_en_menos_de_1500_ms()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory, "Tenant Carga");
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            sp.GetRequiredService<ITenantActual>().Establecer(s.TenantId, null);
            var db = sp.GetRequiredService<PrestamosDbContext>();
            var codigos = sp.GetRequiredService<IPrestamosRepositorio>();
            var ahora = DateTimeOffset.UtcNow;

            var clientes = Enumerable.Range(0, 200).Select(i => new Cliente(new DatosCliente(
                $"Cliente{i}", "Carga Demo", $"8{i:0000000}", $"9{i:00000000}", "Calle Ficticia", null, null))).ToList();
            db.Clientes.AddRange(clientes);
            await db.SaveChangesAsync();

            for (var i = 0; i < 1000; i++)
            {
                var modalidad = i % 3 == 0 ? Modalidad.Semanal : Modalidad.Diario;
                var condiciones = new CondicionesPrestamo(
                    1000m, TipoInteres.Tasa, 0.15m, null, modalidad, null, null, 20, null,
                    Hoy.AddDays(-(i % 15)), null, 0.01m);
                var prestamo = Prestamo.Crear(await codigos.SiguienteCodigoAsync(CancellationToken.None), clientes[i % 200].Id, condiciones, null, ahora);
                db.Prestamos.Add(prestamo);
                if (i % 100 == 99)
                {
                    await db.SaveChangesAsync();
                }
            }

            await db.SaveChangesAsync();
        }

        (await s.Get("/api/v1/tablero")).Ok(); // calienta JIT y plan de consulta
        var medidas = new List<long>();
        for (var i = 0; i < 3; i++)
        {
            var reloj = Stopwatch.StartNew();
            var r = (await s.Get("/api/v1/tablero")).Ok();
            medidas.Add(reloj.ElapsedMilliseconds);
            r["vencidos"].GetArrayLength().Should().BeGreaterThan(0);
        }

        var resumen = (await s.Get("/api/v1/prestamos?estado=Activo&pageSize=100")).Ok();
        resumen["total"].GetInt32().Should().Be(1000);
        medidas.Max().Should().BeLessThan(1500, $"mediciones (ms): {string.Join(", ", medidas)}");
        Console.WriteLine($"[rendimiento] tablero con 1000 préstamos activos (ms): {string.Join(", ", medidas)}");
    }
}

/// <summary>Almacenamiento Azure Blob contra Azurite real (contenedor efímero de Testcontainers).</summary>
public class AzureBlobTests : IAsyncLifetime
{
    private readonly AzuriteContainer _azurite = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:latest")
        .WithCommand("--skipApiVersionCheck")
        .Build();

    public Task InitializeAsync() => _azurite.StartAsync();

    public Task DisposeAsync() => _azurite.DisposeAsync().AsTask();

    [Fact]
    public async Task Los_contratos_se_guardan_y_descargan_desde_Azurite_con_aislamiento_por_tenant()
    {
        var sql = new Testcontainers.MsSql.MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        try
        {
            var cadena = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(sql.GetConnectionString()) { InitialCatalog = "PrestamosAzure" }.ConnectionString;
            await using var factory = new ApiFactory(cadena, azurite: _azurite.GetConnectionString());
            var a = await Sesion.NuevaAsync(factory);
            var b = await Sesion.NuevaAsync(factory);
            var prestamo = await a.PrestamoAsync(Diario(1000m, 6));
            var id = prestamo.GetProperty("id").GetGuid();

            (await a.Post($"/api/v1/prestamos/{id}/contrato/generar")).Ok();
            var pdf = await a.Http.GetAsync($"/api/v1/prestamos/{id}/contrato/pdf");
            pdf.StatusCode.Should().Be(HttpStatusCode.OK);
            var bytes = await pdf.Content.ReadAsByteArrayAsync();
            System.Text.Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");

            var firmado = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
            using var form = new MultipartFormDataContent();
            var parte = new ByteArrayContent(firmado);
            parte.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(parte, "archivo", "firmado.png");
            (await a.Http.PostAsync($"/api/v1/prestamos/{id}/contrato/firmado", form)).StatusCode.Should().Be(HttpStatusCode.OK);
            var descarga = await a.Http.GetAsync($"/api/v1/prestamos/{id}/contrato/firmado");
            descarga.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
            (await descarga.Content.ReadAsByteArrayAsync()).Should().Equal(firmado);

            // Los blobs quedan bajo el prefijo del tenant y en un contenedor privado.
            var contenedor = new Azure.Storage.Blobs.BlobContainerClient(_azurite.GetConnectionString(), "prestamos-pruebas");
            var nombres = new List<string>();
            await foreach (var blob in contenedor.GetBlobsAsync())
            {
                nombres.Add(blob.Name);
            }

            nombres.Should().HaveCountGreaterThanOrEqualTo(2);
            nombres.Should().Contain(n => n.StartsWith(a.TenantId.ToString("N") + "/", StringComparison.Ordinal));
            nombres.Should().NotContain(n => n.StartsWith(b.TenantId.ToString("N") + "/", StringComparison.Ordinal));
            (await contenedor.GetAccessPolicyAsync()).Value.BlobPublicAccess.Should().Be(Azure.Storage.Blobs.Models.PublicAccessType.None);

            (await b.Get($"/api/v1/prestamos/{id}/contrato/firmado")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        }
        finally
        {
            await sql.DisposeAsync();
        }
    }
}
