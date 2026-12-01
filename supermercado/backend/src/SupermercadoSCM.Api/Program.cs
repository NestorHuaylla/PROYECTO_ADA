using SupermercadoSCM.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// 1. Leer cadena de conexión (de user-secrets en local o variable ConnectionStrings__SqlServer en servidor)
var connectionString = builder.Configuration.GetConnectionString("SqlServer") ?? string.Empty;

// 2. Registrar la fábrica de conexiones para inyección de dependencias
builder.Services.AddSingleton<ISqlConnectionFactory>(_ => new SqlConnectionFactory(connectionString));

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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("ScmCors");
app.UseAuthorization();
app.MapControllers();

app.Run();