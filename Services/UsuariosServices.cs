using DLeon_Asociados_Web.Context;
using DLeon_Asociados_Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DLeon_Asociados_Web.Services;

public class UsuariosServices(IDbContextFactory<Contexto> contextFactory, IConfiguration configuration)
{
    public const int LargoMinimoContrasena = 8;
    private static readonly PasswordHasher<Usuarios> Hasher = new();

    public async Task<List<Usuarios>> ObtenerTodos()
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();
        return await contexto.Usuarios
            .AsNoTracking()
            .Include(u => u.Rol)
            .Where(u => u.Existe)
            .OrderBy(u => u.Nombre)
            .ToListAsync();
    }

    public async Task Crear(Usuarios usuario, string? contrasena)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ValidarContrasena(contrasena, obligatoria: true);

        await using var contexto = await contextFactory.CreateDbContextAsync();
        var nuevo = new Usuarios
        {
            Nombre = Limpiar(usuario.Nombre),
            Email = NormalizarEmail(usuario.Email),
            Activo = usuario.Activo,
            RolId = usuario.RolId,
            FechaCreacion = DateTime.UtcNow
        };
        await Validar(contexto, nuevo, null);
        nuevo.PasswordHash = Hasher.HashPassword(nuevo, contrasena!);

        contexto.Usuarios.Add(nuevo);
        await contexto.SaveChangesAsync();
    }

    /// <summary>Si <paramref name="contrasena"/> viene vacía se conserva la actual.</summary>
    public async Task<bool> Actualizar(Usuarios usuario, string? contrasena)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ValidarContrasena(contrasena, obligatoria: false);

        await using var contexto = await contextFactory.CreateDbContextAsync();
        var existente = await contexto.Usuarios.FirstOrDefaultAsync(u => u.Id == usuario.Id && u.Existe);
        if (existente is null)
        {
            return false;
        }

        existente.Nombre = Limpiar(usuario.Nombre);
        existente.Email = NormalizarEmail(usuario.Email);
        existente.Activo = usuario.Activo;
        existente.RolId = usuario.RolId;
        await Validar(contexto, existente, existente.Id);

        if (!string.IsNullOrEmpty(contrasena))
        {
            existente.PasswordHash = Hasher.HashPassword(existente, contrasena);
        }

        await contexto.SaveChangesAsync();
        return true;
    }

    public async Task<bool> Eliminar(int id)
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();
        var usuario = await contexto.Usuarios.FirstOrDefaultAsync(u => u.Id == id && u.Existe);
        if (usuario is null)
        {
            return false;
        }

        usuario.Existe = false;
        usuario.Activo = false;
        await contexto.SaveChangesAsync();
        return true;
    }

    /// <summary>Devuelve el usuario si el correo y la contraseña coinciden y está activo con un rol vigente.</summary>
    public async Task<Usuarios?> VerificarCredenciales(string? email, string? contrasena)
    {
        var correo = NormalizarEmail(email);
        await using var contexto = await contextFactory.CreateDbContextAsync();
        var usuario = await contexto.Usuarios
            .AsNoTracking()
            .Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.Email == correo && u.Existe);

        if (usuario is null)
        {
            // Mismo trabajo que con un usuario real, para no revelar por tiempo si el correo existe.
            Hasher.VerifyHashedPassword(new Usuarios(), HashFicticio, contrasena ?? string.Empty);
            return null;
        }

        var resultado = Hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, contrasena ?? string.Empty);
        if (resultado == PasswordVerificationResult.Failed || !usuario.Activo || usuario.Rol is not { Existe: true })
        {
            return null;
        }

        return usuario;
    }

    /// <summary>Estado actual de un usuario para revalidar sesiones abiertas.</summary>
    public async Task<Usuarios?> ObtenerVigente(int id)
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();
        return await contexto.Usuarios
            .AsNoTracking()
            .Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.Id == id && u.Existe && u.Activo && u.Rol != null && u.Rol.Existe);
    }

    public static void ValidarContrasena(string? contrasena, bool obligatoria)
    {
        if (string.IsNullOrEmpty(contrasena))
        {
            if (obligatoria)
            {
                throw new InvalidOperationException("La contraseña es obligatoria.");
            }

            return;
        }

        if (contrasena.Length < LargoMinimoContrasena
            || !contrasena.Any(char.IsLetter)
            || !contrasena.Any(char.IsDigit))
        {
            throw new InvalidOperationException(
                $"La contraseña debe tener al menos {LargoMinimoContrasena} caracteres, con letras y números.");
        }
    }

    private async Task Validar(Contexto contexto, Usuarios usuario, int? idActual)
    {
        if (usuario.Nombre.Length < 3)
        {
            throw new InvalidOperationException("El nombre debe tener al menos 3 caracteres.");
        }

        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(usuario.Email) || usuario.Email.Length > 150)
        {
            throw new InvalidOperationException("Escribe un correo válido.");
        }

        var correoAdmin = configuration["AdminAuth:Email"];
        if (string.Equals(usuario.Email, correoAdmin, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Ese correo está reservado para el administrador principal.");
        }

        if (await contexto.Usuarios.AnyAsync(u => u.Existe && u.Email == usuario.Email && (idActual == null || u.Id != idActual)))
        {
            throw new InvalidOperationException("Ya existe un usuario con ese correo.");
        }

        if (!await contexto.Roles.AnyAsync(r => r.Id == usuario.RolId && r.Existe))
        {
            throw new InvalidOperationException("Selecciona un rol válido.");
        }
    }

    private static readonly string HashFicticio = Hasher.HashPassword(new Usuarios(), Guid.NewGuid().ToString());

    private static string Limpiar(string? valor) =>
        string.Join(' ', (valor ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string NormalizarEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();
}
