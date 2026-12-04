using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using DLeon_Asociados_Web.Context;
using DLeon_Asociados_Web.Models;
using Microsoft.EntityFrameworkCore;

namespace DLeon_Asociados_Web.Services;

public class RepuestosServices(IDbContextFactory<Contexto> contextFactory)
{
    public async Task<List<Repuestos>> ObtenerTodos()
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();

        return await contexto.Repuestos
            .AsNoTracking()
            .Include(repuesto => repuesto.ProveedorDetalle)
            .Include(repuesto => repuesto.DetallesProveedores).ThenInclude(detalle => detalle.Proveedor)
            .Where(repuesto => repuesto.Existe)
            .OrderBy(repuesto => repuesto.Nombre)
            .ToListAsync();
    }

    public async Task<Repuestos> Crear(Repuestos repuesto, IReadOnlyCollection<int>? proveedoresIds = null)
    {
        ArgumentNullException.ThrowIfNull(repuesto);
        Validar(repuesto);

        repuesto.Existe = true;
        await using var contexto = await contextFactory.CreateDbContextAsync();
        await using var transaccion = await contexto.Database.BeginTransactionAsync();
        await AsignarProveedor(contexto, repuesto);
        repuesto.ProveedorDetalle = null;
        contexto.Repuestos.Add(repuesto);
        await contexto.SaveChangesAsync();
        await SincronizarProveedores(contexto, repuesto, proveedoresIds ?? (repuesto.ProveedorId.HasValue ? [repuesto.ProveedorId.Value] : []));
        await contexto.SaveChangesAsync();
        await transaccion.CommitAsync();
        return repuesto;
    }

    public async Task<bool> Actualizar(Repuestos repuesto, IReadOnlyCollection<int>? proveedoresIds = null)
    {
        ArgumentNullException.ThrowIfNull(repuesto);
        Validar(repuesto);

        await using var contexto = await contextFactory.CreateDbContextAsync();
        await using var transaccion = await contexto.Database.BeginTransactionAsync();
        var existente = await contexto.Repuestos
            .FirstOrDefaultAsync(item => item.Id == repuesto.Id && item.Existe);

        if (existente is null)
        {
            return false;
        }

        await AsignarProveedor(contexto, repuesto);
        existente.Nombre = repuesto.Nombre.Trim();
        existente.Marca = repuesto.Marca.Trim();
        existente.Tipo = repuesto.Tipo.Trim();
        existente.Tamano = NormalizarOpcional(repuesto.Tamano);
        existente.Disponibles = repuesto.Disponibles;
        existente.PrecioUnitario = repuesto.PrecioUnitario;
        existente.Proveedor = NormalizarOpcional(repuesto.Proveedor);
        existente.ProveedorId = repuesto.ProveedorId;

        await contexto.Entry(existente).Collection(item => item.DetallesProveedores).LoadAsync();
        await SincronizarProveedores(contexto, existente, proveedoresIds ?? (repuesto.ProveedorId.HasValue ? [repuesto.ProveedorId.Value] : []));

        await contexto.SaveChangesAsync();
        await transaccion.CommitAsync();
        return true;
    }

    public async Task<List<Proveedores>> ObtenerProveedoresDisponibles()
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();
        return await contexto.Proveedores.AsNoTracking().Where(item => item.Existe && item.Estado == "Activo").OrderBy(item => item.Nombre).ToListAsync();
    }

    private static async Task SincronizarProveedores(Contexto contexto, Repuestos repuesto, IReadOnlyCollection<int> ids)
    {
        var deseados = ids.Distinct().ToHashSet();
        var validos = await contexto.Proveedores.Where(item => item.Existe && item.Estado == "Activo" && deseados.Contains(item.Id)).Select(item => item.Id).ToListAsync();
        if (validos.Count != deseados.Count) throw new InvalidOperationException("Selecciona proveedores activos registrados.");
        foreach (var actual in repuesto.DetallesProveedores.Where(item => !deseados.Contains(item.ProveedorId)).ToList()) contexto.ProveedoresRepuestos.Remove(actual);
        foreach (var id in deseados.Where(id => repuesto.DetallesProveedores.All(item => item.ProveedorId != id)))
            repuesto.DetallesProveedores.Add(new ProveedorRepuesto { Repuesto = repuesto, ProveedorId = id });
    }

    public async Task<bool> Eliminar(int id)
    {
        await using var contexto = await contextFactory.CreateDbContextAsync();
        var repuesto = await contexto.Repuestos
            .FirstOrDefaultAsync(item => item.Id == id && item.Existe);

        if (repuesto is null)
        {
            return false;
        }

        repuesto.Existe = false;
        await contexto.SaveChangesAsync();
        return true;
    }

    public async Task<(int Importados, int Omitidos)> ImportarCsv(Stream archivo)
    {
        ArgumentNullException.ThrowIfNull(archivo);

        using var lector = new StreamReader(archivo, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var contenido = await lector.ReadToEndAsync();
        var filas = ParsearCsv(contenido);
        if (filas.Count == 0)
        {
            throw new InvalidOperationException("El archivo CSV está vacío.");
        }

        var encabezados = filas[0]
            .Select(NormalizarEncabezado)
            .ToList();
        var indices = ObtenerIndices(encabezados);

        await using var contexto = await contextFactory.CreateDbContextAsync();
        await using var transaccion = await contexto.Database.BeginTransactionAsync();
        var proveedores = await contexto.Proveedores
            .Where(item => item.Existe && item.Estado == "Activo")
            .ToDictionaryAsync(item => item.Nombre.Trim(), item => item.Id, StringComparer.OrdinalIgnoreCase);

        var importados = 0;
        var omitidos = 0;

        foreach (var fila in filas.Skip(1))
        {
            if (fila.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            Repuestos? repuestoImportado = null;
            try
            {
                repuestoImportado = new Repuestos
                {
                    Nombre = ObtenerValor(fila, indices, "nombre").Trim(),
                    Marca = ObtenerValor(fila, indices, "marca").Trim(),
                    Tipo = ObtenerValor(fila, indices, "tipo").Trim(),
                    Tamano = NormalizarOpcional(ObtenerValor(fila, indices, "tamano")),
                    Disponibles = ParsearEntero(ObtenerValor(fila, indices, "disponibles")),
                    PrecioUnitario = ParsearDecimal(ObtenerValor(fila, indices, "precio"))
                };

                var proveedor = NormalizarOpcional(ObtenerValor(fila, indices, "proveedor"));
                if (!string.IsNullOrEmpty(proveedor))
                {
                    if (!proveedores.TryGetValue(proveedor, out var proveedorId))
                    {
                        throw new InvalidOperationException($"Proveedor no encontrado: {proveedor}");
                    }
                    repuestoImportado.ProveedorId = proveedorId;
                    repuestoImportado.Proveedor = proveedor;
                }

                Validar(repuestoImportado);
                contexto.Repuestos.Add(repuestoImportado);
                await contexto.SaveChangesAsync();
                if (repuestoImportado.ProveedorId.HasValue)
                {
                    contexto.ProveedoresRepuestos.Add(new ProveedorRepuesto
                    {
                        RepuestoId = repuestoImportado.Id,
                        ProveedorId = repuestoImportado.ProveedorId.Value
                    });
                    await contexto.SaveChangesAsync();
                }
                importados++;
            }
            catch (Exception)
            {
                if (repuestoImportado is not null)
                {
                    var entrada = contexto.Entry(repuestoImportado);
                    if (entrada.State is EntityState.Added or EntityState.Modified)
                    {
                        entrada.State = EntityState.Detached;
                    }
                }
                omitidos++;
            }
        }

        await transaccion.CommitAsync();
        return (importados, omitidos);
    }

    private static List<List<string>> ParsearCsv(string contenido)
    {
        var filas = new List<List<string>>();
        var fila = new List<string>();
        var campo = new StringBuilder();
        var dentroDeComillas = false;

        for (var i = 0; i < contenido.Length; i++)
        {
            var caracter = contenido[i];
            if (caracter == '"')
            {
                if (dentroDeComillas && i + 1 < contenido.Length && contenido[i + 1] == '"')
                {
                    campo.Append('"');
                    i++;
                }
                else
                {
                    dentroDeComillas = !dentroDeComillas;
                }
            }
            else if (!dentroDeComillas && (caracter == ',' || caracter == ';'))
            {
                fila.Add(campo.ToString().Trim());
                campo.Clear();
            }
            else if (!dentroDeComillas && (caracter == '\r' || caracter == '\n'))
            {
                if (caracter == '\r' && i + 1 < contenido.Length && contenido[i + 1] == '\n')
                {
                    i++;
                }
                fila.Add(campo.ToString().Trim());
                campo.Clear();
                if (fila.Any(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    filas.Add(fila);
                }
                fila = new List<string>();
            }
            else
            {
                campo.Append(caracter);
            }
        }

        if (campo.Length > 0 || fila.Count > 0)
        {
            fila.Add(campo.ToString().Trim());
            if (fila.Any(valor => !string.IsNullOrWhiteSpace(valor)))
            {
                filas.Add(fila);
            }
        }

        return filas;
    }

    private static string NormalizarEncabezado(string valor)
    {
        var normalizado = valor.Trim().ToLowerInvariant();
        normalizado = normalizado.Replace("á", "a").Replace("é", "e").Replace("í", "i")
            .Replace("ó", "o").Replace("ú", "u").Replace("ñ", "n")
            .Replace(" ", "").Replace("-", "").Replace("_", "");
        return normalizado switch
        {
            "cantidad" or "cantidaddisponible" or "stock" => "disponibles",
            "preciounitario" or "precio_unitario" or "precio-unitario" => "precio",
            "tamaño" or "tamano" or "compatibilidad" => "tamano",
            "supplier" => "proveedor",
            _ => normalizado
        };
    }

    private static Dictionary<string, int> ObtenerIndices(IReadOnlyList<string> encabezados)
    {
        var indices = encabezados
            .Select((nombre, indice) => (nombre, indice))
            .ToDictionary(item => item.nombre, item => item.indice);

        foreach (var requerido in new[] { "nombre", "marca", "tipo", "disponibles", "precio" })
        {
            if (!indices.ContainsKey(requerido))
            {
                throw new InvalidOperationException($"Falta el encabezado obligatorio '{requerido}'.");
            }
        }

        return indices;
    }

    private static string ObtenerValor(IReadOnlyList<string> fila, IReadOnlyDictionary<string, int> indices, string nombre)
    {
        if (!indices.TryGetValue(nombre, out var indice) || indice >= fila.Count)
        {
            return string.Empty;
        }
        return fila[indice];
    }

    private static int ParsearEntero(string valor)
    {
        if (!int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var resultado))
        {
            throw new InvalidOperationException("Cantidad disponible no válida.");
        }
        return resultado;
    }

    private static decimal ParsearDecimal(string valor)
    {
        if (decimal.TryParse(valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var resultado))
        {
            return resultado;
        }
        if (decimal.TryParse(valor.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out resultado))
        {
            return resultado;
        }
        throw new InvalidOperationException("Precio no válido.");
    }

    private static void Validar(Repuestos repuesto)
    {
        repuesto.Nombre = repuesto.Nombre.Trim();
        repuesto.Marca = repuesto.Marca.Trim();
        repuesto.Tipo = repuesto.Tipo.Trim();
        repuesto.Tamano = NormalizarOpcional(repuesto.Tamano);
        repuesto.Proveedor = NormalizarOpcional(repuesto.Proveedor);

        var errores = new List<ValidationResult>();
        var contextoValidacion = new ValidationContext(repuesto);
        if (!Validator.TryValidateObject(repuesto, contextoValidacion, errores, validateAllProperties: true))
        {
            throw new InvalidOperationException(string.Join(" ", errores.Select(error => error.ErrorMessage)));
        }
    }

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static async Task AsignarProveedor(Contexto contexto, Repuestos repuesto)
    {
        if (repuesto.ProveedorId is null)
        {
            repuesto.Proveedor = NormalizarOpcional(repuesto.Proveedor);
            return;
        }

        var proveedor = await contexto.Proveedores
            .FirstOrDefaultAsync(item => item.Id == repuesto.ProveedorId && item.Existe);
        if (proveedor is null)
        {
            throw new InvalidOperationException("Selecciona un proveedor registrado.");
        }

        if (proveedor.Estado != "Activo")
        {
            var proveedorActualId = repuesto.Id == 0
                ? null
                : await contexto.Repuestos
                    .Where(item => item.Id == repuesto.Id && item.Existe)
                    .Select(item => item.ProveedorId)
                    .FirstOrDefaultAsync();
            if (proveedorActualId != proveedor.Id)
            {
                throw new InvalidOperationException("Solo puedes asignar repuestos a proveedores activos.");
            }
        }

        repuesto.Proveedor = proveedor.Nombre;
    }
}
