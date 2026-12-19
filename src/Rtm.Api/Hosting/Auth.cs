using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Rtm.Api.Hosting;

public static class Policies
{
    public const string Designer = nameof(Designer);
    public const string Publisher = nameof(Publisher);
    public const string Submitter = nameof(Submitter);
    public const string Reader = nameof(Reader);
}

public static class AuthSetup
{
    /// <summary>
    /// OIDC JWT bearer against Keycloak when <c>Auth:Authority</c> is set. Without it (local development) all
    /// policies allow anonymous access, and a warning is logged at startup.
    /// Keycloak puts realm roles in <c>realm_access.roles</c>; configure a client-scope mapper that emits a flat
    /// <c>roles</c> claim, or set <c>Auth:RoleClaim</c>.
    /// </summary>
    public static IServiceCollection AddRtmAuth(this IServiceCollection services, IConfiguration configuration, out bool enabled)
    {
        var authority = configuration["Auth:Authority"];
        var isEnabled = !string.IsNullOrWhiteSpace(authority);
        enabled = isEnabled;

        if (isEnabled)
        {
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(o =>
                {
                    o.Authority = authority;
                    o.Audience = configuration["Auth:Audience"];
                    o.MapInboundClaims = false;
                    o.TokenValidationParameters.NameClaimType = "preferred_username";
                    o.TokenValidationParameters.RoleClaimType = configuration["Auth:RoleClaim"] ?? "roles";
                });
        }
        else
        {
            services.AddAuthentication();
        }

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Reader, p => Require(p, isEnabled))
            .AddPolicy(Policies.Designer, p => Require(p, isEnabled, "rtm-designer", "rtm-publisher"))
            .AddPolicy(Policies.Publisher, p => Require(p, isEnabled, "rtm-publisher"))
            .AddPolicy(Policies.Submitter, p => Require(p, isEnabled, "rtm-submitter"));

        return services;
    }

    public static string UserName(this ClaimsPrincipal user) =>
        user.Identity?.Name ?? user.FindFirst("sub")?.Value ?? "anonymous";

    private static void Require(Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder policy, bool enabled, params string[] roles)
    {
        if (!enabled)
        {
            policy.RequireAssertion(_ => true);
            return;
        }

        policy.RequireAuthenticatedUser();
        if (roles.Length > 0)
        {
            policy.RequireRole(roles);
        }
    }
}
