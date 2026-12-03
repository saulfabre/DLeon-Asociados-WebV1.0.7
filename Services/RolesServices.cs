using DLeon_Asociados_Web.Context;
using DLeon_Asociados_Web.Models;
using Microsoft.EntityFrameworkCore;

namespace DLeon_Asociados_Web.Services;

public class RolesServices(IDbContextFactory<Contexto> contextFactory)
{
    public async Task<List<Roles>> ObtenerTodos()
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();
        return await contexto.Roles
            .AsNoTracking()
            .Where(rol => rol.Existe)
            .OrderBy(rol => rol.Nombre)
            .ToListAsync();
    }

    public async Task<Roles> Crear(Roles rol, IEnumerable<string> permisos)
    {
        ArgumentNullException.ThrowIfNull(rol);
        await using var contexto = await contextFactory.CreateDbContextAsync();

        var nuevo = new Roles
        {
            Nombre = Normalizar(rol.Nombre),
            Descripcion = NormalizarOpcional(rol.Descripcion),
            Permisos = string.Join(',', ValidarPermisos(permisos)),
            FechaCreacion = DateTime.UtcNow
        };
        await ValidarNombreUnico(contexto, nuevo.Nombre, null);

        contexto.Roles.Add(nuevo);
        await contexto.SaveChangesAsync();
        return nuevo;
    }

    public async Task<bool> Actualizar(Roles rol, IEnumerable<string> permisos)
    {
        ArgumentNullException.ThrowIfNull(rol);
        await using var contexto = await contextFactory.CreateDbContextAsync();

        var existente = await contexto.Roles.FirstOrDefaultAsync(item => item.Id == rol.Id && item.Existe);
        if (existente is null)
        {
            return false;
        }

        var nombre = Normalizar(rol.Nombre);
        await ValidarNombreUnico(contexto, nombre, rol.Id);

        existente.Nombre = nombre;
        existente.Descripcion = NormalizarOpcional(rol.Descripcion);
        existente.Permisos = string.Join(',', ValidarPermisos(permisos));
        await contexto.SaveChangesAsync();
        return true;
    }

    public async Task<bool> Eliminar(int id)
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();
        var rol = await contexto.Roles.FirstOrDefaultAsync(item => item.Id == id && item.Existe);
        if (rol is null)
        {
            return false;
        }

        var usuarios = await contexto.Usuarios.CountAsync(u => u.Existe && u.RolId == id);
        if (usuarios > 0)
        {
            throw new InvalidOperationException(
                $"No se puede eliminar: {usuarios} usuario(s) tienen este rol. Cámbiales el rol primero.");
        }

        rol.Existe = false;
        await contexto.SaveChangesAsync();
        return true;
    }

    private static IReadOnlyList<string> ValidarPermisos(IEnumerable<string> permisos)
    {
        var validos = ModulosSistema.Normalizar(permisos);
        if (validos.Count == 0)
        {
            throw new InvalidOperationException("Selecciona al menos un módulo para el rol.");
        }

        return validos;
    }

    private static async Task ValidarNombreUnico(Contexto contexto, string nombre, int? idActual)
    {
        if (nombre.Length < 3)
        {
            throw new InvalidOperationException("El nombre debe tener al menos 3 caracteres.");
        }

        var repetido = await contexto.Roles.AnyAsync(item =>
            item.Existe && item.Nombre == nombre && (idActual == null || item.Id != idActual));
        if (repetido)
        {
            throw new InvalidOperationException($"Ya existe un rol llamado \"{nombre}\".");
        }
    }

    private static string Normalizar(string? valor) =>
        string.Join(' ', (valor ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string? NormalizarOpcional(string? valor)
    {
        var limpio = Normalizar(valor);
        return limpio.Length == 0 ? null : limpio;
    }
}
