using System.ComponentModel.DataAnnotations;

namespace DLeon_Asociados_Web.Models;

public class Usuarios
{
    [Key]
    public int Id { get; set; }

    public bool Existe { get; set; } = true;

    /// <summary>Un usuario inactivo no puede iniciar sesión, pero se conserva.</summary>
    public bool Activo { get; set; } = true;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 120 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "Escribe un correo válido.")]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [StringLength(300)]
    public string PasswordHash { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Selecciona un rol.")]
    public int RolId { get; set; }

    public Roles? Rol { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
