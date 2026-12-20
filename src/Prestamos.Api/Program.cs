using Prestamos.Api;
using Prestamos.Infrastructure.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.AddApi();

var app = builder.Build();
app.UseApi();

await app.Services.InicializarBaseDeDatosAsync(app.Configuration);
await app.RunAsync();

await Log.CloseAndFlushAsync();

public partial class Program;
