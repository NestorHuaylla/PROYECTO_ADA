using System.Diagnostics;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using SupermercadoSCM.Infrastructure.Persistence;

namespace SupermercadoSCM.Api.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController(ISqlConnectionFactory connectionFactory) : ControllerBase
{
    [HttpGet("db")]
    public async Task<IActionResult> CheckDatabase()
    {
        var sw = Stopwatch.StartNew();
        await using var conn = connectionFactory.CreateConnection();
        await conn.OpenAsync();

        // Dapper en acción: consulta escalar + consulta de tu vista MRP
        var totalTablas = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.tables;");
        var stockMrp = await conn.QueryAsync("SELECT * FROM dbo.vw_StockAptoMRP;");

        sw.Stop();
        return Ok(new
        {
            status = "conectado",
            baseDatos = conn.Database,
            totalTablas,
            latenciaMs = sw.ElapsedMilliseconds,
            stockMrp
        });
    }
}