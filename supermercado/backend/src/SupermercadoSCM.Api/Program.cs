using SupermercadoSCM.Api.Middleware;
using SupermercadoSCM.Application.Services;
using SupermercadoSCM.Domain.Interfaces;
using SupermercadoSCM.Infrastructure.Persistence;
using SupermercadoSCM.Infrastructure.Repositories;

// Activar mapeo automático snake_case (SQL) -> PascalCase (C#) en Dapper
DapperConfig.Configure();

var builder = WebApplication.CreateBuilder(args);

// 1. Leer cadena de conexión (de user-secrets en local o variable ConnectionStrings__SqlServer en servidor)
var connectionString = builder.Configuration.GetConnectionString("SqlServer") ?? string.Empty;

// 2. Registrar fábrica de conexiones, repositorios Dapper y servicio de aplicación
builder.Services.AddSingleton<ISqlConnectionFactory>(_ => new SqlConnectionFactory(connectionString));
builder.Services.AddScoped<ICatalogRepository, CatalogRepository>();
builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
builder.Services.AddScoped<IProcurementRepository, ProcurementRepository>();
builder.Services.AddScoped<IOperationsRepository, OperationsRepository>();
builder.Services.AddScoped<IScmWorkflowService, ScmWorkflowService>();

// 3. Configurar CORS para que React (puerto 3000) pueda llamar a la API
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("ScmCors", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("ScmCors");
app.UseAuthorization();
app.MapControllers();

app.Run();