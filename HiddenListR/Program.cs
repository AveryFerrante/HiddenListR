using HiddenListR;
using HiddenListR.Auth;
using HiddenListR.Domain;
using HiddenListR.Middleware;
using HiddenListR.Services;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

var appSettings = builder.Configuration.Get<AppSettings>() ?? new AppSettings();
builder.Services.AddSingleton(appSettings);

builder.Services.AddDomain(appSettings.ConnectionStrings.DefaultConnection);
builder.ConfigureAppAuthentication(appSettings);

builder.Services.AddScoped<RequestUserContext>();
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.AddPolicy(AdminOnlyAttribute.PolicyName, AdminOnlyAttribute.ConfigurePolicy);
});
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AddPageRoute("/Events/Index", "");
    options.Conventions.AllowAnonymousToPage("/Login/Index");
    options.Conventions.AllowAnonymousToFolder("/Api/Auth");
    options.Conventions.AllowAnonymousToPage("/Error");
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseMiddleware<UserContextMiddleware>();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
