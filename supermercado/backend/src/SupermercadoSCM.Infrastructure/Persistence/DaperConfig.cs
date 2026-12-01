using Dapper;

namespace SupermercadoSCM.Infrastructure.Persistence;

public static class DapperConfig
{
    private static bool _configured;

    public static void Configure()
    {
        if (_configured) return;
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        _configured = true;
    }
}
