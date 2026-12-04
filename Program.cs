using DLeon_Asociados_Web.Components;
using DLeon_Asociados_Web.Context;
using DLeon_Asociados_Web.Models;
using DLeon_Asociados_Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddDbContextFactory<Contexto>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("SqlConStr")));

builder.Services.AddScoped<VehiculosServices>();
builder.Services.AddScoped<SegurosServices>();
builder.Services.AddScoped<ClientesServices>();
builder.Services.AddScoped<GarantiasServices>();
builder.Services.AddScoped<RepuestosServices>();
builder.Services.AddScoped<ProveedoresStore>();
builder.Services.AddScoped<RolesServices>();
builder.Services.AddScoped<UsuariosServices>();

// Autenticación: el panel de administración exige iniciar sesión con contraseña.
builder.Services.AddSingleton<AdminAuthService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "DLeon.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.AccessDeniedPath = "/acceso-denegado";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        // Si a un usuario lo desactivan o le cambian el rol, la sesión abierta se actualiza (o se cierra).
        options.Events.OnValidatePrincipal = async context =>
        {
            if (context.Principal is null)
            {
                return;
            }

            var auth = context.HttpContext.RequestServices.GetRequiredService<AdminAuthService>();
            var (valido, nuevo) = await auth.RevalidarAsync(context.Principal);
            if (!valido)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
            else if (nuevo is not null)
            {
                context.ReplacePrincipal(nuevo);
                context.ShouldRenew = true;
            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    // Una política por módulo: "modulo:vehiculos", "modulo:roles", etc.
    foreach (var (clave, _) in ModulosSistema.Todos)
    {
        options.AddPolicy(ModulosSistema.Politica(clave),
            policy => policy.RequireAuthenticatedUser().RequireClaim(ModulosSistema.TipoClaimPermiso, clave));
    }
});
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseStaticFiles();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapPost("/logout", async (HttpContext context) =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/login");
}).RequireAuthorization().WithMetadata(new Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute());

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
