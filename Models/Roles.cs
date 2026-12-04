using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DLeon_Asociados_Web.Models;

public class Roles
{
    [Key]
    public int Id { get; set; }

    public bool Existe { get; set; } = true;

    [Required(ErrorMessage = "El nombre del rol es obligatorio.")]
    [StringLength(60, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 60 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(250, ErrorMessage = "La descripción no puede pasar de 250 caracteres.")]
    public string? Descripcion { get; set; }

    /// <summary>Claves de <see cref="ModulosSistema"/> separadas por coma.</summary>
    [StringLength(500)]
    public string Permisos { get; set; } = string.Empty;

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public ICollection<Usuarios> Usuarios { get; set; } = new List<Usuarios>();

    [NotMapped]
    public IReadOnlyList<string> ListaPermisos => ModulosSistema.Normalizar(Permisos);
}

/// <summary>Módulos del panel a los que un rol puede tener acceso.</summary>
public static class ModulosSistema
{
    public static IReadOnlyList<(string Clave, string Nombre)> Todos { get; } =
    [
        ("dashboard", "Panel de control"),
        ("vehiculos", "Vehículos"),
        ("clientes", "Clientes"),
        ("repuestos", "Repuestos"),
        ("seguros", "Seguros"),
        ("garantias", "Garantías"),
        ("proveedores", "Proveedores"),
        ("roles", "Roles"),
        ("usuarios", "Usuarios")
    ];

    /// <summary>Página de inicio de cada módulo (para redirigir tras iniciar sesión).</summary>
    public static string RutaDe(string clave) => clave switch
    {
        "dashboard" => "/dashboard",
        "vehiculos" => "/vehiculos",
        "clientes" => "/clientes",
        "repuestos" => "/Repuestos",
        "seguros" => "/Seguros",
        "garantias" => "/Garantias",
        "proveedores" => "/Proveedores",
        "roles" => "/roles",
        "usuarios" => "/usuarios",
        _ => "/"
    };

    public const string TipoClaimPermiso = "permiso";

    public static string Politica(string clave) => "modulo:" + clave;

    public static string NombreDe(string clave) =>
        Todos.FirstOrDefault(m => m.Clave == clave).Nombre ?? clave;

    /// <summary>Deja solo claves válidas, sin repetir y en el orden del menú.</summary>
    public static IReadOnlyList<string> Normalizar(IEnumerable<string>? claves)
    {
        var set = (claves ?? []).Select(c => c.Trim().ToLowerInvariant()).ToHashSet();
        return Todos.Where(m => set.Contains(m.Clave)).Select(m => m.Clave).ToList();
    }

    public static IReadOnlyList<string> Normalizar(string? permisos) =>
        Normalizar((permisos ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries));
}
