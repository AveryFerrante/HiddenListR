using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace HiddenListR.Auth;

public static class AuthenticationExtensions
{
    public static WebApplicationBuilder ConfigureAppAuthentication(
        this WebApplicationBuilder builder,
        AppSettings appSettings)
    {
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "hlr.auth";
                options.LoginPath = "/Login";
                options.ExpireTimeSpan = TimeSpan.FromHours(appSettings.Auth.CookieExpirationHours);
                options.SlidingExpiration = true;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.Events.OnRedirectToLogin = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api"))
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    }

                    context.Response.Redirect("/Login");
                    return Task.CompletedTask;
                };
            });

        return builder;
    }
}
