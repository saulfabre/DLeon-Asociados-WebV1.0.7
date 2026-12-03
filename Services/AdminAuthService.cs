using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using DLeon_Asociados_Web.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace DLeon_Asociados_Web.Services;

/// <summary>
/// Inicio de sesión del panel. Acepta al administrador principal (configuración "AdminAuth",
/// acceso total) y a los usuarios de la tabla Usuarios (acceso según los módulos de su rol).
/// Bloquea temporalmente los intentos fallidos repetidos.
/// </summary>
public sealed class AdminAuthService(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<AdminAuthService> logger)
{
    public const string ClaimUsuarioId = "usuario_id";
    public const string ClaimNombre = "nombre";
    public const string ClaimVerificado = "verificado";
    public const string IdAdministrador = "admin";

    /// <summary>Cada cuánto se vuelve a leer de la base el rol/estado de una sesión abierta.</summary>
    public static readonly TimeSpan IntervaloRevalidacion = TimeSpan.FromMinutes(1);

    private const int MaxIntentos = 5;
    private static readonly TimeSpan Bloqueo = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (int Fallos, DateTimeOffset Desde)> _intentos = new();
    private readonly PasswordHasher<string> _hasher = new();

    public bool EstaBloqueado(string clave, out TimeSpan restante)
    {
        restante = TimeSpan.Zero;
        if (!_intentos.TryGetValue(clave, out var estado) || estado.Fallos < MaxIntentos)
        {
            return false;
        }

        restante = estado.Desde + Bloqueo - DateTimeOffset.UtcNow;
        if (restante <= TimeSpan.Zero)
        {
            _intentos.TryRemove(clave, out _);
            return false;
        }

        return true;
    }

    public async Task<ClaimsPrincipal?> ValidarAsync(string? correo, string? contrasena, string claveIntento)
    {
        var principal = ValidarAdministrador(correo, contrasena);

        if (principal is null && !EsCorreoAdministrador(correo))
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var usuarios = scope.ServiceProvider.GetRequiredService<UsuariosServices>();
            var usuario = await usuarios.VerificarCredenciales(correo, contrasena);
            if (usuario is not null)
            {
                principal = CrearPrincipal(usuario);
            }
        }

        if (principal is null)
        {
            _intentos.AddOrUpdate(claveIntento,
                _ => (1, DateTimeOffset.UtcNow),
                (_, e) => (e.Fallos + 1, DateTimeOffset.UtcNow));
            logger.LogWarning("Intento de inicio de sesión fallido desde {Clave}.", claveIntento);
            return null;
        }

        _intentos.TryRemove(claveIntento, out _);
        return principal;
    }

    /// <summary>
    /// Revalida una sesión abierta: si el usuario fue desactivado o eliminado devuelve null;
    /// si no, devuelve un principal con los permisos actuales de su rol.
    /// </summary>
    public async Task<(bool Valido, ClaimsPrincipal? Nuevo)> RevalidarAsync(ClaimsPrincipal actual)
    {
        var id = actual.FindFirstValue(ClaimUsuarioId);
        if (id == IdAdministrador)
        {
            return (true, null);
        }

        if (!int.TryParse(id, out var usuarioId))
        {
            return (false, null);
        }

        var verificado = actual.FindFirstValue(ClaimVerificado);
        if (long.TryParse(verificado, out var ticks)
            && DateTimeOffset.UtcNow - new DateTimeOffset(ticks, TimeSpan.Zero) < IntervaloRevalidacion)
        {
            return (true, null);
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UsuariosServices>();
        var usuario = await usuarios.ObtenerVigente(usuarioId);
        return usuario is null ? (false, null) : (true, CrearPrincipal(usuario));
    }

    /// <summary>Primera página a la que el usuario tiene acceso.</summary>
    public static string PaginaInicial(ClaimsPrincipal usuario)
    {
        var permiso = ModulosSistema.Todos
            .Select(m => m.Clave)
            .FirstOrDefault(clave => usuario.HasClaim(ModulosSistema.TipoClaimPermiso, clave));
        return permiso is null ? "/acceso-denegado" : ModulosSistema.RutaDe(permiso);
    }

    /// <summary>Devuelve la URL solo si es una ruta local segura; evita redirecciones abiertas.</summary>
    public static string? UrlLocalSegura(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || !url.StartsWith('/')
            || url.StartsWith("//")
            || url.StartsWith("/\\")
            || !Uri.IsWellFormedUriString(url, UriKind.Relative))
        {
            return null;
        }

        return url;
    }

    private bool EsCorreoAdministrador(string? correo) =>
        string.Equals(correo?.Trim(), configuration["AdminAuth:Email"], StringComparison.OrdinalIgnoreCase);

    private ClaimsPrincipal? ValidarAdministrador(string? correo, string? contrasena)
    {
        var correoConfigurado = configuration["AdminAuth:Email"];
        var hashConfigurado = configuration["AdminAuth:PasswordHash"];

        if (string.IsNullOrWhiteSpace(correoConfigurado) || string.IsNullOrWhiteSpace(hashConfigurado))
        {
            logger.LogError("Falta la configuración AdminAuth:Email / AdminAuth:PasswordHash.");
            return null;
        }

        if (!EsCorreoAdministrador(correo))
        {
            return null;
        }

        var resultado = _hasher.VerifyHashedPassword(correoConfigurado, hashConfigurado, contrasena ?? string.Empty);
        if (resultado == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var claims = new List<Claim>
        {
            new(ClaimUsuarioId, IdAdministrador),
            new(ClaimTypes.Name, correoConfigurado),
            new(ClaimNombre, "Administrador"),
            new(ClaimTypes.Role, "Administrador")
        };
        claims.AddRange(ModulosSistema.Todos.Select(m => new Claim(ModulosSistema.TipoClaimPermiso, m.Clave)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    private static ClaimsPrincipal CrearPrincipal(Usuarios usuario)
    {
        var claims = new List<Claim>
        {
            new(ClaimUsuarioId, usuario.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, usuario.Email),
            new(ClaimNombre, usuario.Nombre),
            new(ClaimTypes.Role, usuario.Rol?.Nombre ?? string.Empty),
            new(ClaimVerificado, DateTimeOffset.UtcNow.UtcTicks.ToString(CultureInfo.InvariantCulture))
        };
        claims.AddRange((usuario.Rol?.ListaPermisos ?? []).Select(p => new Claim(ModulosSistema.TipoClaimPermiso, p)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }
}
