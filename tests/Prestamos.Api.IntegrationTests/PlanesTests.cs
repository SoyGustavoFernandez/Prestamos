using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class PlanesTests(ApiFixture fixture)
{
    private const string Password = "Prueba-Segura-123";

    private static async Task<(HttpClient Cliente, JsonElement Usuario)> Entrar(HttpClient cliente, string email)
    {
        var r = await cliente.PostAsJsonAsync("/api/v1/auth/registro",
            new { nombreNegocio = "Negocio Plan", nombre = "Persona", email, password = Password, aceptaTerminos = true });
        var sesion = await r.Content.ReadFromJsonAsync<JsonElement>();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesion.GetProperty("accessToken").GetString());
        return (cliente, sesion.GetProperty("usuario"));
    }

    private static async Task<HttpResponseMessage> Prestar(HttpClient c)
    {
        var creado = await c.PostAsJsonAsync("/api/v1/clientes",
            new { nombres = "Ana", apellidos = "Prueba", telefono = $"9{Random.Shared.Next(10_000_000, 99_999_999)}" });
        var id = (await creado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        return await c.PostAsJsonAsync("/api/v1/prestamos", new
        {
            clienteId = id, capital = 300, tipoInteres = "SinInteres", modalidad = "Diario", numeroCuotas = 3,
            fechaEntrega = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)).ToString("yyyy-MM-dd"),
        });
    }

    [Fact]
    public async Task El_panel_es_solo_del_dueno_y_sus_limites_y_planes_se_aplican()
    {
        var correoDueno = $"dueno{Guid.NewGuid():N}@example.test";
        // Base propia: los límites son globales.
        var fabrica = new ApiFactory(fixture.CadenaConexion($"Planes{Guid.NewGuid():N}"))
            .WithWebHostBuilder(b => b.UseSetting("Owner:Email", correoDueno));
        var opciones = new WebApplicationFactoryClientOptions { HandleCookies = false };
        var (dueno, datosDueno) = await Entrar(fabrica.CreateClient(opciones), correoDueno);
        var (otro, datosOtro) = await Entrar(fabrica.CreateClient(opciones), $"o{Guid.NewGuid():N}@example.test");

        // Con contraseña y sin verificar, ni siquiera el correo del dueño entra al panel.
        datosDueno.GetProperty("esDueno").GetBoolean().Should().BeFalse();
        (await dueno.GetAsync("/api/v1/dueno/panel")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await using (var conexion = new Microsoft.Data.SqlClient.SqlConnection(
            fabrica.Services.GetService(typeof(Microsoft.Extensions.Configuration.IConfiguration)) is Microsoft.Extensions.Configuration.IConfiguration c
                ? c["ConnectionStrings:Prestamos"] : null))
        {
            await conexion.OpenAsync();
            await using var comando = conexion.CreateCommand();
            comando.CommandText = "UPDATE AspNetUsers SET EmailConfirmed = 1 WHERE Email = @email";
            comando.Parameters.AddWithValue("@email", correoDueno);
            await comando.ExecuteNonQueryAsync();
        }

        (await otro.GetAsync("/api/v1/dueno/panel")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otro.PutAsJsonAsync("/api/v1/dueno/limites",
            new { prestamosActivos = 5, contratos = 5, exportacionesMes = 5, diasResumen = 5, cobradores = 5 }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await dueno.PutAsJsonAsync("/api/v1/dueno/limites",
            new { prestamosActivos = 1, contratos = 10, exportacionesMes = 3, diasResumen = 14, cobradores = 1 }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Prestar(otro)).StatusCode.Should().Be(HttpStatusCode.Created);
        var bloqueado = await Prestar(otro);
        bloqueado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await bloqueado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("plan_limite");

        (await otro.PutAsJsonAsync("/api/v1/dueno/precios", new { precioMensual = 1, precioAnual = 1 }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await dueno.PutAsJsonAsync("/api/v1/dueno/precios",
            new { precioMensual = 35, precioAnual = 350, yape = "987654321", whatsapp = "" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var planes = await otro.GetFromJsonAsync<JsonElement>("/api/v1/planes");
        planes.GetProperty("precios").GetProperty("precioMensual").GetDecimal().Should().Be(35);
        planes.GetProperty("precios").GetProperty("yape").GetString().Should().Be("51987654321");

        // Ya tiene dos clientes: con el tope en dos no puede registrar otro.
        await dueno.PutAsJsonAsync("/api/v1/dueno/limites",
            new { prestamosActivos = 1, contratos = 10, exportacionesMes = 3, diasResumen = 14, cobradores = 1, clientes = 2 });
        var tercero = await otro.PostAsJsonAsync("/api/v1/clientes", new { nombres = "Ana", apellidos = "Prueba", telefono = "912345678" });
        tercero.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await tercero.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("plan_limite");

        // El QR: solo el dueño lo sube y debe ser una imagen de verdad.
        var png = Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        (await otro.PutAsJsonAsync("/api/v1/dueno/qr", new { imagen = png })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var falso = await dueno.PutAsJsonAsync("/api/v1/dueno/qr", new { imagen = Convert.ToBase64String("<svg/>"u8.ToArray()) });
        falso.IsSuccessStatusCode.Should().BeFalse();
        (await dueno.PutAsJsonAsync("/api/v1/dueno/qr", new { imagen = png })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await otro.GetFromJsonAsync<JsonElement>("/api/v1/planes")).GetProperty("qr").GetString()
            .Should().Be("data:image/png;base64," + png);

        var idOtro = datosOtro.GetProperty("tenantId").GetString();
        (await dueno.PutAsJsonAsync($"/api/v1/dueno/cuentas/{idOtro}/plan", new { plan = "Pago" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Prestar(otro)).StatusCode.Should().Be(HttpStatusCode.Created);

        var panel = await dueno.GetStringAsync("/api/v1/dueno/panel");
        var cuenta = JsonDocument.Parse(panel).RootElement.GetProperty("cuentas").EnumerateArray()
            .Single(x => x.GetProperty("id").GetString() == idOtro);
        cuenta.GetProperty("prestamos").GetInt32().Should().Be(2);
        cuenta.GetProperty("clientes").GetInt32().Should().Be(3);
        cuenta.GetProperty("plan").GetString().Should().Be("Pago");
        panel.Should().NotContain("Ana", "el panel no expone datos de los clientes de cada negocio");
    }
}
