namespace Prestamos.Api.Infrastructure;

/// <summary>
/// En el ambiente publicado la API sirve también la aplicación Angular (copiada a `wwwroot`), para que sea un solo
/// Container App y un solo origen. En docker compose no hay `wwwroot` y de eso se encarga nginx.
/// </summary>
internal static class AplicacionWeb
{
    public static bool Incluida(IWebHostEnvironment entorno) => entorno.WebRootFileProvider.GetFileInfo("index.html").Exists;

    public static bool EsRutaDeApi(PathString ruta) =>
        ruta.StartsWithSegments("/api") || ruta.StartsWithSegments("/health");

    public static void MapAplicacionWeb(this WebApplication app)
    {
        // Sin esto, una ruta de API inexistente devolvería la página en vez de 404.
        app.Map("/api/{**resto}", () => Results.NotFound()).AllowAnonymous();
        app.MapFallbackToFile("index.html").AllowAnonymous();
    }
}
