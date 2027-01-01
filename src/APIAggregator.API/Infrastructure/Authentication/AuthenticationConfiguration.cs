using Microsoft.AspNetCore.Authorization;

namespace APIAggregator.API.Infrastructure.Authentication;

/// <summary>
/// The API accepts JWT bearer tokens but does not issue them. Who may issue them is set in
/// "Authentication:Schemes:Bearer", which AddJwtBearer reads by itself.
/// </summary>
public static class AuthenticationConfiguration
{
    public const string ReadAggregation = nameof(ReadAggregation);
    public const string ReadStatistics = nameof(ReadStatistics);

    public static IServiceCollection AddTokenAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication().AddJwtBearer();

        services.AddAuthorizationBuilder()
            // Applies to every endpoint without its own policy, so a new one is never open by mistake
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(ReadAggregation, policy => policy.RequireAssertion(context => HasScope(context, "aggregation.read")))
            .AddPolicy(ReadStatistics, policy => policy.RequireRole("admin"));

        return services;
    }

    // Some providers send one claim for each scope, others send one claim with all of them separated by spaces
    private static bool HasScope(AuthorizationHandlerContext context, string scope) =>
        context.User.FindAll("scope").SelectMany(claim => claim.Value.Split(' ')).Contains(scope);
}
