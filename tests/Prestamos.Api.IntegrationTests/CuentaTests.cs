using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class CuentaTests(ApiFixture fixture)
{
    private const string Password = "Prueba-Segura-123";

    private async Task<(HttpClient Cliente, string Email, string Negocio)> CuentaConDatos()
    {
        var cliente = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var email = $"c{Guid.NewGuid():N}@example.test";
        var negocio = $"Negocio {Guid.NewGuid():N}"[..20];
        var registro = await cliente.PostAsJsonAsync("/api/v1/auth/registro",
            new { nombreNegocio = negocio, nombre = "Persona Demo", email, password = Password, aceptaTerminos = true });
        var sesion = await registro.Content.ReadFromJsonAsync<JsonElement>();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesion.GetProperty("accessToken").GetString());
        var creado = await cliente.PostAsJsonAsync("/api/v1/clientes",
            new { nombres = "Ana", apellidos = "Prueba", telefono = "987654321" });
        var clienteId = (await creado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        var prestamo = await cliente.PostAsJsonAsync("/api/v1/prestamos", new
        {
            clienteId, capital = 300, tipoInteres = "SinInteres", modalidad = "Diario", numeroCuotas = 3,
            fechaEntrega = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)).ToString("yyyy-MM-dd"),
        });
        prestamo.StatusCode.Should().Be(HttpStatusCode.Created, await prestamo.Content.ReadAsStringAsync());
        return (cliente, email, negocio);
    }

    [Fact]
    public async Task Eliminar_la_cuenta_borra_solo_los_datos_propios()
    {
        var a = await CuentaConDatos();
        var b = await CuentaConDatos();

        var exportado = await a.Cliente.GetAsync("/api/v1/cuenta/exportar");
        exportado.StatusCode.Should().Be(HttpStatusCode.OK);
        var texto = await exportado.Content.ReadAsStringAsync();
        texto.Should().Contain(a.Email).And.NotContain(b.Email);

        (await a.Cliente.PostAsJsonAsync("/api/v1/cuenta/eliminar", new { confirmacion = "otro" }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await a.Cliente.PostAsJsonAsync("/api/v1/cuenta/eliminar", new { confirmacion = a.Negocio }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await a.Cliente.PostAsJsonAsync("/api/v1/auth/login", new { email = a.Email, password = Password }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var deB = await b.Cliente.GetFromJsonAsync<JsonElement>("/api/v1/cuenta/exportar");
        deB.GetProperty("clientes").GetArrayLength().Should().Be(1);
        deB.GetProperty("prestamos").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Sin_aceptar_los_terminos_no_se_crea_la_cuenta()
    {
        var respuesta = await fixture.Factory.CreateClient().PostAsJsonAsync("/api/v1/auth/registro",
            new { nombreNegocio = "Demo", nombre = "Persona", email = $"t{Guid.NewGuid():N}@example.test", password = Password });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
