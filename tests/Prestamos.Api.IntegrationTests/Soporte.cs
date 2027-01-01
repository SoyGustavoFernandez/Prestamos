using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Prestamos.Api.IntegrationTests;

public sealed record Resp(HttpStatusCode Estado, JsonElement Json, byte[] Bytes, HttpResponseMessage Mensaje)
{
    public string Code => Json.ValueKind == JsonValueKind.Object && Json.TryGetProperty("code", out var c) ? c.GetString()! : string.Empty;

    public JsonElement this[string propiedad] => Json.GetProperty(propiedad);

    public Resp Ok(HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Estado.Should().Be(esperado, because: Json.ToString());
        return this;
    }

    public Resp Falla(HttpStatusCode esperado, string codigo)
    {
        Estado.Should().Be(esperado, because: Json.ToString());
        Code.Should().Be(codigo);
        return this;
    }
}

/// <summary>Un tenant recién registrado y un cliente HTTP autenticado con su token.</summary>
public sealed class Sesion
{
    public const string Password = "Prueba-Segura-123";

    public static readonly DateOnly Hoy = DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Lima")).DateTime);

    public Sesion(HttpClient http, string email, Guid tenantId)
    {
        Http = http;
        Email = email;
        TenantId = tenantId;
    }

    public HttpClient Http { get; }

    public string Email { get; }

    public Guid TenantId { get; }

    public static async Task<Sesion> NuevaAsync(ApiFactory factory, string negocio = "Créditos Demo")
    {
        var http = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var email = $"u{Guid.NewGuid():N}@example.test";
        var respuesta = await http.PostAsJsonAsync("/api/v1/auth/registro",
            new { nombreNegocio = negocio, nombre = "Persona Demo", email, password = Password, aceptaTerminos = true });
        respuesta.EnsureSuccessStatusCode();
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.GetProperty("accessToken").GetString());
        return new Sesion(http, email, json.GetProperty("usuario").GetProperty("tenantId").GetGuid());
    }

    public async Task<Resp> Enviar(HttpMethod metodo, string ruta, object? cuerpo = null)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta);
        if (cuerpo is not null)
        {
            peticion.Content = JsonContent.Create(cuerpo);
        }

        return await Leer(await Http.SendAsync(peticion));
    }

    public Task<Resp> Get(string ruta) => Enviar(HttpMethod.Get, ruta);

    public Task<Resp> Post(string ruta, object? cuerpo = null) => Enviar(HttpMethod.Post, ruta, cuerpo ?? new { });

    public Task<Resp> Put(string ruta, object cuerpo) => Enviar(HttpMethod.Put, ruta, cuerpo);

    public Task<Resp> Delete(string ruta) => Enviar(HttpMethod.Delete, ruta);

    public static async Task<Resp> Leer(HttpResponseMessage r)
    {
        var bytes = await r.Content.ReadAsByteArrayAsync();
        var json = default(JsonElement);
        if (bytes.Length > 0 && (r.Content.Headers.ContentType?.MediaType ?? string.Empty).Contains("json"))
        {
            json = JsonDocument.Parse(bytes).RootElement.Clone();
        }

        return new Resp(r.StatusCode, json, bytes, r);
    }

    // ---------- Atajos de negocio ----------

    public static object ClienteBody(string dni, string telefono = "900000001", string nombres = "Ana", string apellidos = "Prueba Demo") =>
        new { nombres, apellidos, dni, telefono, direccion = "Calle Ficticia 1", referencia = (string?)null, notas = (string?)null };

    private static int _dni = 10000000;

    public static string DniNuevo() => Interlocked.Increment(ref _dni).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public async Task<Guid> ClienteAsync(string? dni = null, string telefono = "900000001", string nombres = "Ana")
    {
        var r = (await Post("/api/v1/clientes", ClienteBody(dni ?? DniNuevo(), telefono, nombres))).Ok(HttpStatusCode.Created);
        return r["id"].GetGuid();
    }

    public static object Diario(decimal capital = 1000m, int cuotas = 30, int entregaHaceDias = 0, decimal? tasa = 0.15m) => new
    {
        capital,
        tipoInteres = tasa is null ? "SinInteres" : "Tasa",
        tasaInteres = tasa,
        modalidad = "Diario",
        numeroCuotas = cuotas,
        fechaEntrega = Hoy.AddDays(-entregaHaceDias).ToString("yyyy-MM-dd"),
    };

    public static object FechaLibre(decimal capital = 1000m, int entregaHaceDias = 10, int venceEnDias = 20, decimal? tasa = 0.15m) => new
    {
        capital,
        tipoInteres = tasa is null ? "SinInteres" : "Tasa",
        tasaInteres = tasa,
        modalidad = "FechaLibre",
        numeroCuotas = 1,
        fechaEntrega = Hoy.AddDays(-entregaHaceDias).ToString("yyyy-MM-dd"),
        fechaPrimeraCuota = Hoy.AddDays(venceEnDias).ToString("yyyy-MM-dd"),
    };

    /// <summary>Crea un préstamo y devuelve su detalle.</summary>
    public async Task<JsonElement> PrestamoAsync(Guid clienteId, object condiciones)
    {
        var json = JsonSerializer.SerializeToElement(condiciones);
        var cuerpo = new Dictionary<string, object?> { ["clienteId"] = clienteId };
        foreach (var p in json.EnumerateObject())
        {
            cuerpo[p.Name] = p.Value;
        }

        return (await Post("/api/v1/prestamos", cuerpo)).Ok(HttpStatusCode.Created).Json;
    }

    public async Task<JsonElement> PrestamoAsync(object condiciones) => await PrestamoAsync(await ClienteAsync(), condiciones);

    public async Task<JsonElement> DetalleAsync(Guid prestamoId) => (await Get($"/api/v1/prestamos/{prestamoId}")).Ok().Json;

    public Task<Resp> PagarAsync(JsonElement prestamo, decimal monto, Guid? clave = null, string? version = null, string? fecha = null) =>
        Post($"/api/v1/prestamos/{prestamo.GetProperty("id").GetGuid()}/pagos", new
        {
            idempotencyKey = clave ?? Guid.NewGuid(),
            version = version ?? prestamo.GetProperty("version").GetString(),
            monto,
            fechaPago = fecha ?? Hoy.ToString("yyyy-MM-dd"),
            medio = "Efectivo",
            nota = (string?)null,
        });
}
