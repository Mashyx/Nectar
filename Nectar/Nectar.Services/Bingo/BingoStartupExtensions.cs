using Microsoft.Extensions.DependencyInjection;
using Nectar.Services.Bingo.Boards;
using Nectar.Services.Bingo.Rules;

namespace Nectar.Services.Bingo;

public static class BingoStartupExtensions
{
    public static IServiceCollection AddBingoRules(this IServiceCollection services)
    {
        services.AddTransient<BingoRuleEngine>();
        services.AddSingleton<BingoBoardService>();
        return services;
    }
}
