using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Prestamos.Application.Auth;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class FuncionesTests(ApiFixture fixture)
{
    private const string Password = "Prueba-Segura-123";

    private sealed class Buzon : IEnviadorCorreo
    {
        public ConcurrentQueue<CorreoSaliente> Correos { get; } = new();

        public bool Configurado => true;

        public Task EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Enqueue(correo);
            return Task.CompletedTask;
        }
    }

    private static void Usar(HttpClient c, JsonElement sesion) =>
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion.GetProperty("accessToken").GetString());

    private static async Task<(string Cliente, string Prestamo, string Version)> Prestar(HttpClient c, string nombres)
    {
        var creado = await c.PostAsJsonAsync("/api/v1/clientes",
            new { nombres, apellidos = "Prueba", telefono = $"9{Random.Shared.Next(10_000_000, 99_999_999)}" });
        var cliente = (await creado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        var r = await c.PostAsJsonAsync("/api/v1/prestamos", new
        {
            clienteId = cliente, capital = 300, tipoInteres = "SinInteres", modalidad = "Diario", numeroCuotas = 3,
            fechaEntrega = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)).ToString("yyyy-MM-dd"),
        });
        var p = await r.Content.ReadFromJsonAsync<JsonElement>();
        return (cliente, p.GetProperty("id").GetString()!, p.GetProperty("version").GetString()!);
    }

    [Fact]
    public async Task El_cobrador_solo_ve_y_cobra_lo_asignado()
    {
        var buzon = new Buzon();
        var fabrica = fixture.Factory.WithWebHostBuilder(b => b
            .UseSetting("App:UrlPublica", "https://prestamos.example.test")
            .ConfigureTestServices(s => s.AddSingleton<IEnviadorCorreo>(buzon)));
        var opciones = new WebApplicationFactoryClientOptions { HandleCookies = false };
        var dueno = fabrica.CreateClient(opciones);
        var registro = await dueno.PostAsJsonAsync("/api/v1/auth/registro", new
        {
            nombreNegocio = "Con Cobrador", nombre = "Persona", email = $"p{Guid.NewGuid():N}@example.test",
            password = Password, aceptaTerminos = true,
        });
        Usar(dueno, await registro.Content.ReadFromJsonAsync<JsonElement>());
        var suyo = await Prestar(dueno, "Asignado");
        var ajeno = await Prestar(dueno, "Reservado");

        var correo = $"cob{Guid.NewGuid():N}@example.test";
        (await dueno.PostAsJsonAsync("/api/v1/cobradores", new { nombre = "Cobrador Uno", correo }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var id = (await dueno.GetFromJsonAsync<JsonElement>("/api/v1/cobradores"))[0].GetProperty("id").GetString();
        (await dueno.PutAsJsonAsync($"/api/v1/clientes/{suyo.Cliente}/cobrador", new { cobradorId = id }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        for (var i = 0; i < 100 && buzon.Correos.IsEmpty; i++)
        {
            await Task.Delay(50);
        }

        var texto = buzon.Correos.Single(x => x.Para == correo).Texto;
        var token = texto[(texto.IndexOf("/restablecer#", StringComparison.Ordinal) + 13)..].Split(['\r', '\n'])[0];
        var cobrador = fabrica.CreateClient(opciones);
        await cobrador.PostAsJsonAsync("/api/v1/auth/restablecer", new { token, password = Password });
        var login = await cobrador.PostAsJsonAsync("/api/v1/auth/login", new { email = correo, password = Password });
        Usar(cobrador, await login.Content.ReadFromJsonAsync<JsonElement>());

        var tablero = await cobrador.GetStringAsync("/api/v1/tablero");
        tablero.Should().Contain("Asignado").And.NotContain("Reservado");
        (await cobrador.GetStringAsync("/api/v1/prestamos")).Should().NotContain("Reservado");
        (await cobrador.GetAsync($"/api/v1/prestamos/{ajeno.Prestamo}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await cobrador.GetAsync($"/api/v1/clientes/{ajeno.Cliente}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        foreach (var ruta in new[] { "/api/v1/cuenta/exportar", "/api/v1/cobradores", "/api/v1/reportes/anual", "/api/v1/dueno/panel" })
        {
            (await cobrador.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden, ruta);
        }

        (await cobrador.PostAsJsonAsync($"/api/v1/prestamos/{suyo.Prestamo}/anular", new { motivo = "x", version = suyo.Version }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var pago = await cobrador.PostAsJsonAsync($"/api/v1/prestamos/{suyo.Prestamo}/pagos", new
        {
            idempotencyKey = Guid.NewGuid(), version = suyo.Version, monto = 100, medio = "Efectivo",
            fechaPago = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5)).ToString("yyyy-MM-dd"),
        });
        pago.IsSuccessStatusCode.Should().BeTrue(await pago.Content.ReadAsStringAsync());

        await dueno.PutAsJsonAsync($"/api/v1/cobradores/{id}", new { activo = false });
        (await cobrador.GetAsync("/api/v1/tablero")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var excel = await dueno.PostAsync("/api/v1/reportes/excel", null);
        excel.StatusCode.Should().Be(HttpStatusCode.OK);
        (await excel.Content.ReadAsByteArrayAsync()).Take(2).Should().Equal((byte)'P', (byte)'K');
        var reporte = await dueno.GetFromJsonAsync<JsonElement>("/api/v1/reportes/anual");
        var anio = reporte.GetProperty("anio").GetInt32();
        reporte.GetProperty("meses").EnumerateArray().Sum(m => m.GetProperty("cobrado").GetDecimal()).Should().Be(100);
        // Un año anterior a todo movimiento no existe: se muestra el primero con datos.
        var antiguo = await dueno.GetFromJsonAsync<JsonElement>("/api/v1/reportes/anual?anio=1999");
        antiguo.GetProperty("anio").GetInt32().Should().BeInRange(anio - 1, anio);
    }
}
