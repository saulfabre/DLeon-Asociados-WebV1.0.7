using DLeon_Asociados_Web.Models;
using Microsoft.EntityFrameworkCore;

namespace DLeon_Asociados_Web.Context;

public class Contexto : DbContext
{
	public Contexto(DbContextOptions<Contexto> options)
		: base(options)
	{
	}

	public DbSet<Vehiculos> Vehiculos { get; set; }
	public DbSet<Seguros> Seguros { get; set; }
	public DbSet<Clientes> Clientes { get; set; }
	public DbSet<Garantias> Garantias { get; set; }
	public DbSet<Repuestos> Repuestos { get; set; }
	public DbSet<Proveedores> Proveedores { get; set; }
	public DbSet<MarcaProveedor> MarcasProveedor { get; set; }
	public DbSet<ModeloVehiculoProveedor> ModelosVehiculosProveedor { get; set; }
	public DbSet<CategoriaPiezaProveedor> CategoriasPiezasProveedor { get; set; }
	public DbSet<ProveedorMarca> ProveedoresMarcas { get; set; }
	public DbSet<ProveedorModeloVehiculo> ProveedoresModelosVehiculos { get; set; }
	public DbSet<ProveedorCategoriaPieza> ProveedoresCategoriasPiezas { get; set; }
	public DbSet<RepuestoOfertaProveedor> RepuestosOfrecidosProveedor { get; set; }
	public DbSet<ProveedorRepuesto> ProveedoresRepuestos { get; set; }
	public DbSet<Roles> Roles { get; set; }
	public DbSet<Usuarios> Usuarios { get; set; }

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);

		modelBuilder.Entity<Vehiculos>(entity =>
		{
			entity.HasKey(v => v.Id);
			entity.Property(v => v.Marca).HasMaxLength(80).IsRequired();
			entity.Property(v => v.Modelo).HasMaxLength(80).IsRequired();
			entity.Property(v => v.Matricula).HasMaxLength(20).IsRequired();
			entity.Property(v => v.Tipo).HasMaxLength(80).IsRequired();
			entity.Property(v => v.Nombre).HasMaxLength(200).IsRequired();
			entity.Property(v => v.Existe).HasDefaultValue(true);
			entity.Property(v => v.Precio).HasColumnType("decimal(18,2)");
			entity.HasIndex(v => new { v.Marca, v.Modelo });
			entity.HasIndex(v => v.Estado);
		});

		modelBuilder.Entity<Clientes>(entity =>
		{
			entity.HasKey(c => c.Id);
			entity.Property(c => c.Id).HasColumnName("IdCliente");
			entity.Property(c => c.Existe).HasDefaultValue(true);
			entity.Property(c => c.NombreCompleto).HasColumnName("NombreCompleto").HasMaxLength(160).IsUnicode(false).IsRequired();
			entity.Property(c => c.Documento).HasMaxLength(40).IsUnicode(false).IsRequired(false);
			entity.Property(c => c.Telefono).HasMaxLength(30).IsUnicode(false).IsRequired(false);
			entity.Property(c => c.Correo).HasMaxLength(150).IsUnicode(false).IsRequired(false);
			entity.Property(c => c.Direccion).HasMaxLength(250).IsUnicode(false).IsRequired(false);
			entity.HasIndex(c => c.Documento).IsUnique().HasFilter("[Documento] IS NOT NULL AND [Existe] = 1");
		});

		modelBuilder.Entity<Roles>(entity =>
		{
			entity.HasKey(r => r.Id);
			entity.Property(r => r.Existe).HasDefaultValue(true);
			entity.Property(r => r.Nombre).HasMaxLength(60).IsRequired();
			entity.Property(r => r.Descripcion).HasMaxLength(250);
			entity.Property(r => r.Permisos).HasMaxLength(500).HasDefaultValue(string.Empty).IsRequired();
			entity.HasIndex(r => r.Nombre).IsUnique().HasFilter("[Existe] = 1");
		});

		modelBuilder.Entity<Usuarios>(entity =>
		{
			entity.HasKey(u => u.Id);
			entity.Property(u => u.Existe).HasDefaultValue(true);
			entity.Property(u => u.Activo).HasDefaultValue(true);
			entity.Property(u => u.Nombre).HasMaxLength(120).IsRequired();
			entity.Property(u => u.Email).HasMaxLength(150).IsRequired();
			entity.Property(u => u.PasswordHash).HasMaxLength(300).IsRequired();
			entity.HasIndex(u => u.Email).IsUnique().HasFilter("[Existe] = 1");
			entity.HasOne(u => u.Rol)
				.WithMany(r => r.Usuarios)
				.HasForeignKey(u => u.RolId)
				.OnDelete(DeleteBehavior.Restrict);
		});

		modelBuilder.Entity<Seguros>(entity =>
		{
			entity.HasKey(s => s.Id);
			entity.Property(s => s.Existe).HasDefaultValue(true);
			entity.Property(s => s.Tipo).HasMaxLength(80).IsRequired();
			entity.Property(s => s.NumeroSeguro).HasMaxLength(50).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.TipoProveedor).HasMaxLength(20).HasDefaultValue("Propio").IsRequired();
			entity.Property(s => s.ProveedorNombre).HasMaxLength(120).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.ClienteNombre).HasMaxLength(80).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.ClienteApellido).HasMaxLength(80).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.ClienteDocumento).HasMaxLength(40).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.ClienteTelefono).HasMaxLength(30).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.ClienteCorreo).HasMaxLength(150).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.ClienteDireccion).HasMaxLength(250).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(s => s.FechaInicio).HasColumnType("date");
			entity.Property(s => s.FechaExpiracion).HasColumnType("date");
			entity.HasIndex(s => s.VehiculoId);
			entity.HasIndex(s => s.ClienteId);
			entity.HasIndex(s => s.FechaExpiracion);
			entity.HasOne(s => s.Vehiculo)
				.WithMany(v => v.Seguros)
				.HasForeignKey(s => s.VehiculoId)
				.OnDelete(DeleteBehavior.Restrict);
			entity.HasOne(s => s.Cliente)
				.WithMany(c => c.Seguros)
				.HasForeignKey(s => s.ClienteId)
				.OnDelete(DeleteBehavior.SetNull);
		});

		modelBuilder.Entity<Garantias>(entity =>
		{
			entity.HasKey(g => g.Id);
			entity.Property(g => g.Existe).HasDefaultValue(true);
			entity.Property(g => g.Tipo).HasMaxLength(100).IsRequired();
			entity.Property(g => g.FechaInicio).HasColumnType("date");
			entity.Property(g => g.FechaExpiracion).HasColumnType("date");
			entity.HasIndex(g => g.VehiculoId);
			entity.HasIndex(g => g.FechaExpiracion);
			entity.HasOne(g => g.Vehiculo)
				.WithMany()
				.HasForeignKey(g => g.VehiculoId)
				.OnDelete(DeleteBehavior.Restrict);
		});

		modelBuilder.Entity<Repuestos>(entity =>
		{
			entity.HasKey(repuesto => repuesto.Id);
			entity.Property(repuesto => repuesto.Existe).HasDefaultValue(true);
			entity.Property(repuesto => repuesto.Nombre).HasMaxLength(120).IsRequired();
			entity.Property(repuesto => repuesto.Marca).HasMaxLength(80).IsRequired();
			entity.Property(repuesto => repuesto.Tipo).HasMaxLength(80).IsRequired();
			entity.Property(repuesto => repuesto.Tamano).HasMaxLength(120);
			entity.Property(repuesto => repuesto.PrecioUnitario).HasColumnType("decimal(18,2)");
			entity.Property(repuesto => repuesto.Proveedor).HasMaxLength(120);
			entity.HasIndex(repuesto => repuesto.ProveedorId);
			entity.HasOne(repuesto => repuesto.ProveedorDetalle)
				.WithMany(proveedor => proveedor.Repuestos)
				.HasForeignKey(repuesto => repuesto.ProveedorId)
				.OnDelete(DeleteBehavior.SetNull);
		});

		modelBuilder.Entity<Proveedores>(entity =>
		{
			entity.HasKey(proveedor => proveedor.Id);
			entity.Property(proveedor => proveedor.Existe).HasDefaultValue(true);
			entity.Property(proveedor => proveedor.Nombre).HasMaxLength(120).IsRequired();
			entity.Property(proveedor => proveedor.Documento).HasMaxLength(40).IsRequired();
			entity.Property(proveedor => proveedor.Telefono).HasMaxLength(30).IsRequired();
			entity.Property(proveedor => proveedor.Correo).HasMaxLength(150);
			entity.Property(proveedor => proveedor.Ciudad).HasMaxLength(100).IsRequired();
			entity.Property(proveedor => proveedor.Estado).HasMaxLength(20).IsRequired();
			entity.Property(proveedor => proveedor.Direccion).HasMaxLength(250);
			entity.Property(proveedor => proveedor.Descripcion).HasMaxLength(2000).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.TipoProveedor).HasMaxLength(50).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.NombreContacto).HasMaxLength(120).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.PaginaWeb).HasMaxLength(200).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.Pais).HasMaxLength(80).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.Provincia).HasMaxLength(100).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.TerminosPago).HasMaxLength(30).HasDefaultValue("Contado").IsRequired();
			entity.Property(proveedor => proveedor.LimiteCredito).HasColumnType("decimal(18,2)").HasDefaultValue(0m);
			entity.Property(proveedor => proveedor.GarantiaOfrecida).HasMaxLength(1000).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.PoliticaDevolucion).HasMaxLength(1000).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.Observaciones).HasMaxLength(2000).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.TipoVehiculos).HasMaxLength(20).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.PaisProcedencia).HasMaxLength(80).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.TipoPiezas).HasMaxLength(30).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.TipoServicios).HasMaxLength(120).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.Especialidad).HasMaxLength(120).HasDefaultValue(string.Empty).IsRequired();
			entity.Property(proveedor => proveedor.ZonaCobertura).HasMaxLength(200).HasDefaultValue(string.Empty).IsRequired();
		});

		modelBuilder.Entity<MarcaProveedor>(entity =>
		{
			entity.HasKey(marca => marca.Id);
			entity.Property(marca => marca.Nombre).HasMaxLength(80).IsRequired();
			entity.HasIndex(marca => marca.Nombre).IsUnique();
		});

		modelBuilder.Entity<ModeloVehiculoProveedor>(entity =>
		{
			entity.HasKey(modelo => modelo.Id);
			entity.Property(modelo => modelo.Nombre).HasMaxLength(100).IsRequired();
			entity.HasIndex(modelo => modelo.Nombre).IsUnique();
		});

		modelBuilder.Entity<CategoriaPiezaProveedor>(entity =>
		{
			entity.HasKey(categoria => categoria.Id);
			entity.Property(categoria => categoria.Nombre).HasMaxLength(100).IsRequired();
			entity.HasIndex(categoria => categoria.Nombre).IsUnique();
		});

		modelBuilder.Entity<ProveedorMarca>(entity =>
		{
			entity.HasKey(relacion => new { relacion.ProveedorId, relacion.MarcaId });
			entity.HasOne(relacion => relacion.Proveedor)
				.WithMany(proveedor => proveedor.Marcas)
				.HasForeignKey(relacion => relacion.ProveedorId)
				.OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(relacion => relacion.Marca)
				.WithMany(marca => marca.Proveedores)
				.HasForeignKey(relacion => relacion.MarcaId)
				.OnDelete(DeleteBehavior.Restrict);
		});

		modelBuilder.Entity<ProveedorModeloVehiculo>(entity =>
		{
			entity.HasKey(relacion => new { relacion.ProveedorId, relacion.ModeloVehiculoId });
			entity.HasOne(relacion => relacion.Proveedor)
				.WithMany(proveedor => proveedor.ModelosVehiculos)
				.HasForeignKey(relacion => relacion.ProveedorId)
				.OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(relacion => relacion.ModeloVehiculo)
				.WithMany(modelo => modelo.Proveedores)
				.HasForeignKey(relacion => relacion.ModeloVehiculoId)
				.OnDelete(DeleteBehavior.Restrict);
		});

		modelBuilder.Entity<ProveedorCategoriaPieza>(entity =>
		{
			entity.HasKey(relacion => new { relacion.ProveedorId, relacion.CategoriaPiezaId });
			entity.HasOne(relacion => relacion.Proveedor)
				.WithMany(proveedor => proveedor.CategoriasPiezas)
				.HasForeignKey(relacion => relacion.ProveedorId)
				.OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(relacion => relacion.CategoriaPieza)
				.WithMany(categoria => categoria.Proveedores)
				.HasForeignKey(relacion => relacion.CategoriaPiezaId)
				.OnDelete(DeleteBehavior.Restrict);
		});

		modelBuilder.Entity<RepuestoOfertaProveedor>(entity =>
		{
			entity.HasKey(oferta => oferta.Id);
			entity.Property(oferta => oferta.Nombre).HasMaxLength(120).IsRequired();
			entity.Property(oferta => oferta.Marca).HasMaxLength(80).IsRequired();
			entity.Property(oferta => oferta.Tipo).HasMaxLength(80).IsRequired();
			entity.Property(oferta => oferta.Tamano).HasMaxLength(120);
			entity.Property(oferta => oferta.Precio).HasColumnType("decimal(18,2)");
			entity.HasIndex(oferta => oferta.ProveedorId);
			entity.HasOne(oferta => oferta.Proveedor)
				.WithMany(proveedor => proveedor.CatalogoRepuestos)
				.HasForeignKey(oferta => oferta.ProveedorId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<ProveedorRepuesto>(entity =>
		{
			entity.HasKey(detalle => detalle.DetalleProveedorId);
			entity.HasIndex(detalle => new { detalle.ProveedorId, detalle.RepuestoId }).IsUnique();
			entity.Property(detalle => detalle.PrecioCompra).HasColumnType("decimal(18,2)");
			entity.Property(detalle => detalle.CodigoReferencia).HasMaxLength(100);
			entity.Property(detalle => detalle.Observacion).HasMaxLength(500);
			entity.HasOne(detalle => detalle.Proveedor).WithMany(proveedor => proveedor.DetallesRepuestos)
				.HasForeignKey(detalle => detalle.ProveedorId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(detalle => detalle.Repuesto).WithMany(repuesto => repuesto.DetallesProveedores)
				.HasForeignKey(detalle => detalle.RepuestoId).OnDelete(DeleteBehavior.Cascade);
		});
	}
}
