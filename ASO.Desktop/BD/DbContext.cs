using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using ASO.Desktop.Models;
using ASO.Desktop.Configuration;
using ASO.Desktop.Services;

namespace ASO.Desktop.BD;

public class AsoDbContext : DbContext
{
    public DbSet<Empleado> Empleados { get; set; }
    public DbSet<InventoryItem> Inventarios { get; set; }
    public DbSet<EntradaAlmacen> EntradasAlmacen { get; set; }
    public DbSet<FotoArticuloAlmacen> FotosArticulosAlmacen { get; set; }

    // Fase 1 (catálogos simples)
    public DbSet<Proveedor> Proveedores { get; set; }
    public DbSet<ConceptoNomina> ConceptosNomina { get; set; }
    public DbSet<StockCombustible> StockCombustible { get; set; }
    public DbSet<TrasladoCombustible> TrasladosCombustible { get; set; }
    public DbSet<AjusteCombustible> AjustesCombustible { get; set; }

    // Fase 2 (catálogos con relaciones livianas)
    public DbSet<PersonalCampo> PersonalCampo { get; set; }
    public DbSet<ActivoFlota> ActivosFlota { get; set; }
    public DbSet<LecturaTelemetria> LecturasTelemetria { get; set; }
    public DbSet<ReglaMantenimiento> ReglasMantenimiento { get; set; }
    public DbSet<Tarifa> Tarifas { get; set; }

    // Fase 3 (documentos planos)
    public DbSet<Remesa> Remesas { get; set; }
    public DbSet<BoletoPesaje> BoletosPesaje { get; set; }
    public DbSet<FotoBoletoPesaje> FotosBoletosPesaje { get; set; }
    public DbSet<NucleoColaborador> NucleosColaboradores { get; set; }
    public DbSet<JornadaTrabajo> Jornadas { get; set; }
    public DbSet<SalidaInventario> SalidasInventario { get; set; }
    public DbSet<MantenimientoRegistro> MantenimientoRegistros { get; set; }
    public DbSet<ValeCombustible> ValesCombustible { get; set; }
    public DbSet<RecargaCombustible> RecargasCombustible { get; set; }
    public DbSet<FacturaProveedor> FacturasProveedor { get; set; }

    // Fase 4 (documentos con colección anidada)
    public DbSet<Finca> Fincas { get; set; }
    public DbSet<Liquidacion> Liquidaciones { get; set; }
    public DbSet<FacturaCliente> FacturasCliente { get; set; }
    public DbSet<TasaBcv> TasasBcv { get; set; }
    public DbSet<TasaBcvDia> TasasBcvPorDia { get; set; }

    // Fase 5 (evento derivado/adaptador)
    public DbSet<EventoOperacion> EventosOperacion { get; set; }

    // Fase 8 (flujo de compras: requisición y orden de compra)
    public DbSet<Requisicion> Requisiciones { get; set; }
    public DbSet<CotizacionProveedor> CotizacionesProveedor { get; set; }
    public DbSet<OrdenCompra> OrdenesCompra { get; set; }

    // Fase 12 (recepción de mercancía)
    public DbSet<RecepcionMercancia> RecepcionesMercancia { get; set; }

    // Fase 14 (catálogo de lubricantes)

    // Fase 15 (marca de lubricante)

    // Fase 15 (libro de banco)
    public DbSet<CuentaBancaria> CuentasBancarias { get; set; }
    public DbSet<MovimientoBanco> MovimientosBanco { get; set; }

    // Fase 6 (organización y seguridad)
    public DbSet<Organizacion> Organizaciones { get; set; }
    public DbSet<Usuario> Usuarios { get; set; }
    public DbSet<PermisoUsuario> PermisosUsuario { get; set; }
    public DbSet<PeticionCambio> PeticionesCambio { get; set; }

    // Fase 22 (catálogo de zafras — todavía sin el filtro por IDeZafra, ver Services/ZafraActiva.cs)
    public DbSet<Zafra> Zafras { get; set; }
    public DbSet<RegistroAuditoria> RegistrosAuditoria { get; set; }
    public DbSet<RegistroRespaldo> RegistrosRespaldo { get; set; }

    /// <summary>
    /// Organización sobre la que trabaja ESTE contexto. Se toma del ámbito al construirlo y no
    /// cambia después: cada método de las fuentes Sql abre su propio contexto, así que un cambio
    /// de núcleo se refleja en la siguiente consulta sin invalidar nada.
    ///
    /// Es un campo de instancia y no una lectura directa de <see cref="Ambito"/> dentro del filtro
    /// porque EF parametriza el acceso al campo — el modelo se compila una sola vez y el valor
    /// viaja como parámetro de la consulta.
    /// </summary>
    private readonly int? _organizacionId;
    internal int? OrganizacionDelContexto => _organizacionId;
    internal Usuario? Actor { get; } = SesionActual.Instancia.UsuarioActual;

    public AsoDbContext() => _organizacionId = Ambito.OrganizacionId;

    internal AsoDbContext(int organizacionId) => _organizacionId = organizacionId;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            // La cadena de conexión vive en appsettings.json / appsettings.local.json,
            // no en el código. Cada máquina configura la suya sin tocar el repo.
            optionsBuilder.UseSqlServer(AppConfig.ConnectionString);
        }
        optionsBuilder.AddInterceptors(ConexionAuditoria.Instancia);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configuraciones adicionales y restricciones para la tabla Empleados
        modelBuilder.Entity<Empleado>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Cedula).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Cargo).IsRequired().HasMaxLength(100);
            entity.Property(e => e.SueldoMensualUsd).HasPrecision(18, 2);
            entity.Property(e => e.TarifaToneladaUsd).HasPrecision(18, 6);

            // Ignoramos esta propiedad en SQL porque es calculada solo para la UI de WPF
            entity.Ignore(e => e.EstadoTexto);
        });

        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.ToTable("Inventarios", tabla => tabla.HasCheckConstraint("CK_Inventarios_Categoria",
                "[Categoria] COLLATE Latin1_General_100_BIN2 IN (N'Repuestos', N'Variado') " +
                "AND DATALENGTH([Categoria]) = DATALENGTH(RTRIM([Categoria]))"));

            // Definimos el Código como Clave Primaria (Varchar)
            entity.HasKey(i => i.Codigo);
            entity.Property(i => i.Codigo).HasMaxLength(30);

            entity.Property(i => i.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(i => i.Descripcion).HasMaxLength(500);
            entity.Property(i => i.Notas).HasMaxLength(500);
            entity.Property(i => i.Categoria).HasConversion<string>().IsRequired().HasMaxLength(100);
            entity.Property(i => i.Unidad).IsRequired().HasMaxLength(20);
            entity.Property(i => i.Ubicacion).IsRequired().HasMaxLength(50);
            // TODO socio BD: StockActual/StockMinimo pasaron de int a decimal para admitir
            // artículos por metro, kilo o litro. La tabla existente necesita un
            // ALTER COLUMN ... decimal(18,2) antes de usar esta configuración contra SQL.
            entity.Property(i => i.StockActual).HasColumnType("decimal(18,2)").IsRequired();
            entity.Property(i => i.StockMinimo).HasColumnType("decimal(18,2)").IsRequired();

            // Especificamos precisión decimal para dinero (18 enteros, 2 decimales)
            entity.Property(i => i.CostoUnitario).HasColumnType("decimal(18,2)").IsRequired();
            entity.Ignore(i => i.FotoPendiente);
            entity.Ignore(i => i.CambioFoto);

            // Ignoramos miembros calculados en C# para que no busquen columnas físicas en SQL
            entity.Ignore(i => i.Id);          // alias de Codigo para el CRUD genérico (IEntidad<string>)
            entity.Ignore(i => i.ValorTotal);
            entity.Ignore(i => i.Estado);
            entity.Ignore(i => i.EstadoTexto);
            entity.Ignore(i => i.StockTexto);
        });

        // --- Fase 1 (catálogos simples) ---

        modelBuilder.Entity<Proveedor>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(p => p.Rif).HasMaxLength(30);
            entity.Property(p => p.Telefono).HasMaxLength(30);
            entity.Property(p => p.Notas).HasMaxLength(500);

            entity.Ignore(p => p.EstadoTexto);
            entity.Ignore(p => p.Etiqueta);
        });

        modelBuilder.Entity<EntradaAlmacen>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ArticuloCodigo).HasMaxLength(30);
            entity.Property(e => e.ArticuloNombre).HasMaxLength(150);
            entity.Property(e => e.Categoria).HasMaxLength(100);
            entity.Property(e => e.Unidad).HasMaxLength(20);
            entity.Property(e => e.Motivo).HasMaxLength(500);
            entity.Property(e => e.RegistradoPor).HasMaxLength(150);
            entity.Property(e => e.FechaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.Cantidad).HasPrecision(18, 2);
            entity.Property(e => e.ExistenciaAnterior).HasPrecision(18, 2);
            entity.Property(e => e.ExistenciaResultante).HasPrecision(18, 2);
            entity.Property(e => e.CostoUnitario).HasPrecision(18, 2);
            entity.HasIndex(e => new { e.OrganizacionId, e.ArticuloCodigo, e.FechaUtc, e.Id });
            entity.HasIndex(e => new { e.OrganizacionId, e.RecepcionId });
            entity.HasIndex(e => new { e.OrganizacionId, e.Origen, e.Id });
        });

        modelBuilder.Entity<FotoArticuloAlmacen>(entity =>
        {
            entity.HasKey(f => new { f.OrganizacionId, f.ArticuloCodigo });
            entity.Property(f => f.ArticuloCodigo).HasMaxLength(30);
            entity.HasOne<InventoryItem>().WithMany().HasForeignKey(f => f.ArticuloCodigo);
        });

        modelBuilder.Entity<ConceptoNomina>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Nombre).IsRequired().HasMaxLength(150);

            entity.Ignore(c => c.TipoTexto);
            entity.Ignore(c => c.EstadoTexto);
        });

        modelBuilder.Entity<StockCombustible>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Nombre).IsRequired().HasMaxLength(150);
            entity.HasIndex(t => new { t.OrganizacionId, t.Producto, t.Clase })
                .IsUnique().HasFilter("[Clase] >= 2 AND [Producto] IS NOT NULL");
            entity.HasIndex(t => new { t.OrganizacionId, t.Nombre }).IsUnique().HasFilter("[Clase] = 1");
            entity.Property(t => t.CapacidadL).HasColumnType("decimal(18,2)").IsRequired();
            entity.Property(t => t.ExistenciaL).HasColumnType("decimal(18,2)").IsRequired();

            entity.Ignore(t => t.PorcentajeLleno);
            entity.Ignore(t => t.ExistenciaTexto);
            entity.Ignore(t => t.PorcentajeTexto);
            entity.Ignore(t => t.TieneCapacidadFija);
        });

        modelBuilder.Entity<AjusteCombustible>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => new { a.OrganizacionId, a.FechaUtc });
            entity.Property(a => a.StockNombre).HasMaxLength(150);
            entity.Property(a => a.Litros).HasPrecision(18, 2);
            entity.Property(a => a.ExistenciaAnterior).HasPrecision(18, 2);
            entity.Property(a => a.ExistenciaResultante).HasPrecision(18, 2);
            entity.Property(a => a.UsuarioNombre).HasMaxLength(150);
            entity.Property(a => a.AnuladoPorNombre).HasMaxLength(150);
            entity.Property(a => a.Motivo).HasMaxLength(500);
            entity.Property(a => a.MotivoAnulacion).HasMaxLength(500);
            entity.HasOne<StockCombustible>().WithMany().HasForeignKey(a => a.StockId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<TrasladoCombustible>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).ValueGeneratedNever();
            entity.Property(t => t.OrigenNombre).HasMaxLength(150);
            entity.Property(t => t.DestinoNombre).HasMaxLength(150);
            entity.Property(t => t.UsuarioNombre).HasMaxLength(150);
            entity.Property(t => t.Motivo).HasMaxLength(500);
            entity.Property(t => t.Litros).HasPrecision(18, 2);
            entity.HasIndex(t => new { t.OrganizacionId, t.FechaUtc });
            entity.HasOne<StockCombustible>().WithMany().HasForeignKey(t => t.OrigenId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<StockCombustible>().WithMany().HasForeignKey(t => t.DestinoId).OnDelete(DeleteBehavior.NoAction);
        });

        // --- Fase 2 (catálogos con relaciones livianas) ---

        modelBuilder.Entity<PersonalCampo>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(p => p.Cedula).IsRequired().HasMaxLength(20);
            entity.Property(p => p.NucleoCodigo).HasMaxLength(30);

            entity.Ignore(p => p.RolTexto);
            entity.Ignore(p => p.EstadoTexto);
        });

        modelBuilder.Entity<ActivoFlota>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Codigo).IsRequired().HasMaxLength(30);
            entity.Property(a => a.Marca).HasMaxLength(100);
            entity.Property(a => a.Modelo).HasMaxLength(100);
            entity.Property(a => a.Placa).HasMaxLength(20);
            entity.Property(a => a.Descripcion).HasMaxLength(200);
            entity.Property(a => a.Notas).HasMaxLength(500);
            entity.Property(a => a.Propietario).HasMaxLength(150);
            entity.Property(a => a.HorometroHoras).HasColumnType("decimal(18,2)").IsConcurrencyToken();
            entity.Property(a => a.OdometroKm).HasColumnType("decimal(18,2)").IsConcurrencyToken();
            entity.Property(a => a.Tipo).IsConcurrencyToken();

            entity.Ignore(a => a.EsTransporte);
            entity.Ignore(a => a.TieneInstrumento);
            entity.Ignore(a => a.TipoTexto);
            entity.Ignore(a => a.EstadoTexto);
            entity.Ignore(a => a.Etiqueta);
            entity.Ignore(a => a.UsoTexto);
            entity.Ignore(a => a.Glifo);
        });

        modelBuilder.Entity<LecturaTelemetria>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Id).ValueGeneratedNever();
            entity.Property(l => l.Valor).HasColumnType("decimal(18,2)");
            entity.Property(l => l.Autor).HasMaxLength(150);
            entity.Property(l => l.Nota).HasMaxLength(500);
            entity.HasIndex(l => new { l.OrganizacionId, l.ActivoId, l.Fecha });
            entity.HasOne<ActivoFlota>().WithMany().HasForeignKey(l => l.ActivoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReglaMantenimiento>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Revision).IsRequired().HasMaxLength(150);
            entity.Property(r => r.IntervaloHoras).HasColumnType("decimal(18,2)");

            entity.Ignore(r => r.IntervaloTexto);
        });

        modelBuilder.Entity<Tarifa>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Concepto).IsRequired().HasMaxLength(150);
            entity.Property(t => t.MontoPorUnidad).HasColumnType("decimal(18,2)").IsRequired();
            entity.Property(t => t.Notas).HasMaxLength(500);

            entity.Ignore(t => t.ServicioTexto);
            entity.Ignore(t => t.AmbitoTexto);
            entity.Ignore(t => t.UnidadTexto);
            entity.Ignore(t => t.UnidadCorta);
            entity.Ignore(t => t.MontoTexto);
            entity.Ignore(t => t.VigenciaTexto);
            entity.Ignore(t => t.EstadoTexto);
        });

        // --- Fase 22 (catálogo de zafras) ---

        modelBuilder.Entity<Zafra>(entity =>
        {
            entity.HasKey(z => z.Id);
            entity.Property(z => z.Codigo).IsRequired().HasMaxLength(30);
            entity.Property(z => z.MotivoCierre).HasMaxLength(500);
            entity.Property(z => z.Notas).HasMaxLength(500);

            entity.Ignore(z => z.EstadoTexto);
            entity.Ignore(z => z.VigenciaTexto);
        });

        // --- Fase 3 (documentos planos) ---

        modelBuilder.Entity<Remesa>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.FincaCodigoCam).HasMaxLength(30);
            entity.Property(r => r.FincaNombre).HasMaxLength(150);
            entity.Ignore(r => r.FincaIdentificacionTexto);
            entity.Property(r => r.LoteNombre).HasMaxLength(100);
            entity.Property(r => r.TablonNombre).HasMaxLength(100);
            entity.Property(r => r.OperadorNombre).HasMaxLength(150);
            entity.Property(r => r.OperadorAlzadoraNombre).HasMaxLength(150);
            entity.Property(r => r.SupervisorNombre).HasMaxLength(150);
            entity.Property(r => r.NucleoTransporteNombre).HasMaxLength(200);
            entity.Property(r => r.OperadorNucleoCodigo).HasMaxLength(30);
            entity.Property(r => r.TractoristaNombre).HasMaxLength(150);
            entity.Property(r => r.TractoristaNucleoCodigo).HasMaxLength(30);
            entity.Property(r => r.CosechadoraCodigo).HasMaxLength(30);
            entity.Property(r => r.TractorCodigo).HasMaxLength(30);
            entity.Property(r => r.AlzadoraCodigo).HasMaxLength(30);
            entity.Property(r => r.HorometroInicioCosechadora).HasPrecision(18, 2);
            entity.Property(r => r.HorometroFinCosechadora).HasPrecision(18, 2);
            entity.Property(r => r.HorometroInicioTractor).HasPrecision(18, 2);
            entity.Property(r => r.HorometroFinTractor).HasPrecision(18, 2);
            entity.Property(r => r.HorometroInicioAlzadora).HasPrecision(18, 2);
            entity.Property(r => r.HorometroFinAlzadora).HasPrecision(18, 2);
            entity.HasIndex(r => new { r.CosechadoraId, r.OrganizacionId });
            entity.HasIndex(r => new { r.TractorId, r.OrganizacionId });
            entity.HasIndex(r => new { r.AlzadoraId, r.OrganizacionId });
            entity.HasOne<ActivoFlota>().WithMany().HasForeignKey(r => r.CosechadoraId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<ActivoFlota>().WithMany().HasForeignKey(r => r.TractorId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<ActivoFlota>().WithMany().HasForeignKey(r => r.AlzadoraId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.Property(r => r.ChoferNombre).HasMaxLength(150);
            entity.Property(r => r.VehiculoPlaca).HasMaxLength(20);
            entity.Property(r => r.RemolquePlaca).HasMaxLength(20);
            entity.HasIndex(r => new { r.RemolqueId, r.OrganizacionId });
            entity.HasOne<ActivoFlota>().WithMany().HasForeignKey(r => r.RemolqueId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.Ignore(r => r.PlacasTransporteTexto);
            entity.Property(r => r.RemeseroNombre).HasMaxLength(150);
            entity.Property(r => r.NucleoCorteCodigo).HasMaxLength(30);
            entity.Property(r => r.NucleoAlzaEmpujeCodigo).HasMaxLength(30);
            entity.Property(r => r.NucleoTransporteCodigo).HasMaxLength(30);
            entity.Property(r => r.MotivoAnulacion).HasMaxLength(500);
            entity.Property(r => r.PesoBrutoT).HasColumnType("decimal(19,3)");
            entity.Property(r => r.TaraT).HasColumnType("decimal(19,3)");
            entity.Property(r => r.OrdenCosecha).HasMaxLength(30);
            entity.Property(r => r.NumeroCarga).HasMaxLength(30);
            entity.Property(r => r.DistanciaBoletoKm).HasColumnType("decimal(18,2)");
            entity.Ignore(r => r.KilometrosFacturables);
            entity.Ignore(r => r.KilometrosFacturablesTexto);
            entity.Ignore(r => r.UsaBoletosPorUnidad);
            entity.Ignore(r => r.ReferenciaBoleto);
            entity.Ignore(r => r.RecepcionTexto);
            entity.Property(r => r.OdometroInicioKm).HasColumnType("decimal(18,2)");
            entity.Property(r => r.OdometroLlegadaKm).HasColumnType("decimal(18,2)");

            entity.Ignore(r => r.PesoNetoT);
            entity.Ignore(r => r.Facturada);
            entity.Ignore(r => r.TieneBoleto);
            entity.Ignore(r => r.EstadoTexto);
            entity.Ignore(r => r.TipoCosechaTexto);
            entity.Ignore(r => r.UbicacionTexto);
            entity.Ignore(r => r.FacturadaTexto);
            entity.Ignore(r => r.KilometrosRecorridos);
            entity.Ignore(r => r.KilometrosEstimadosRemolque);
            entity.Ignore(r => r.KilometrosTexto);

            // El boleto va en la misma tabla (OwnsOne, no una tabla aparte): hay exactamente uno
            // por remesa y no se consulta por su cuenta. Todas sus columnas quedan nullable, que
            // es lo que permite que una remesa sin cerrar no tenga boleto.
            entity.OwnsOne(r => r.Boleto, boleto =>
            {
                boleto.Property(b => b.Numero).HasMaxLength(50);

                boleto.Property(b => b.Atr).HasColumnType("decimal(18,4)");
                boleto.Property(b => b.Fibra).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.Pureza).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.TrashMineral).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.TrashVegetal).HasColumnType("decimal(18,2)");

                boleto.Property(b => b.MontoCanaEntregada).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.DescuentoCorte).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.DescuentoAlzaEmpuje).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.DescuentoTransporte).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.DescuentoAdministracion).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.DescuentoRural).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.DescuentoInvestigacion).HasColumnType("decimal(18,2)");
                boleto.Property(b => b.ValorLiquido).HasColumnType("decimal(18,2)");

                boleto.Ignore(b => b.TotalDescuentos);
                boleto.Ignore(b => b.DescuentosTarifados);
                boleto.Ignore(b => b.DescuentosDeServicio);
                boleto.Ignore(b => b.NumeroTexto);
                boleto.Ignore(b => b.CalidadTexto);
            });
        });

        modelBuilder.Entity<JornadaTrabajo>(entity =>
        {
            entity.HasKey(j => j.Id);
            entity.Property(j => j.PersonaNombre).HasMaxLength(150);
            entity.Property(j => j.CargoORol).HasMaxLength(100);
            entity.Property(j => j.NucleoCodigo).HasMaxLength(30);
            entity.Property(j => j.Observacion).HasMaxLength(500);

            entity.Ignore(j => j.EstaAbierta);
            entity.Ignore(j => j.HorasTrabajadas);
            entity.Ignore(j => j.HorasTexto);
            entity.Ignore(j => j.TurnoTexto);
            entity.Ignore(j => j.TipoPersonalTexto);
            entity.Ignore(j => j.EstadoTexto);
            entity.Ignore(j => j.EntradaTexto);
            entity.Ignore(j => j.SalidaTexto);
            entity.Ignore(j => j.RemesaTexto);
        });

        modelBuilder.Entity<SalidaInventario>(entity =>
        {
            entity.Property(s => s.CategoriaArticulo).HasMaxLength(100);
            entity.HasKey(s => s.Id);
            entity.Property(s => s.ArticuloCodigo).HasMaxLength(30);
            entity.Property(s => s.ArticuloNombre).HasMaxLength(150);
            entity.Property(s => s.Unidad).HasMaxLength(20);
            entity.Property(s => s.ActivoEtiqueta).HasMaxLength(150);
            entity.Property(s => s.Motivo).HasMaxLength(500);
            entity.Property(s => s.MotivoAnulacion).HasMaxLength(500);
            entity.Property(s => s.Cantidad).HasColumnType("decimal(18,2)").IsRequired();
            entity.Property(s => s.CostoUnitario).HasColumnType("decimal(18,2)").IsRequired();

            entity.Ignore(s => s.CostoTotal);
            entity.Ignore(s => s.EstadoTexto);
            entity.Ignore(s => s.DestinoTexto);
            entity.Ignore(s => s.CantidadTexto);
            entity.Ignore(s => s.CostoTotalTexto);
            entity.Ignore(s => s.MantenimientoTexto);
        });

        modelBuilder.Entity<MantenimientoRegistro>(entity =>
        {
            entity.Property(x => x.TasaBcvReferencia).HasPrecision(18, 4);
            entity.HasKey(m => m.Id);
            entity.Property(m => m.ActivoCodigo).HasMaxLength(30);
            entity.Property(m => m.ActivoEtiqueta).HasMaxLength(150);
            entity.Property(m => m.Descripcion).HasMaxLength(500);
            entity.Property(m => m.RepuestosUsados).HasMaxLength(1000);
            entity.Property(m => m.RealizadoPor).HasMaxLength(150);
            entity.Property(m => m.LecturaUso).HasColumnType("decimal(18,2)");
            entity.Property(m => m.CostoRepuestos).HasColumnType("decimal(18,2)");
            entity.Property(m => m.CostoManoObra).HasColumnType("decimal(18,2)");

            entity.Ignore(m => m.CostoTotal);
            entity.Ignore(m => m.TipoTexto);
            entity.Ignore(m => m.LecturaTexto);
            entity.Ignore(m => m.CostoTotalTexto);
            entity.Ignore(m => m.RemesaTexto);
        });

        modelBuilder.Entity<ValeCombustible>(entity =>
        {
            entity.HasKey(v => v.Id);
            entity.Property(v => v.StockCombustibleNombre).HasMaxLength(150);
            entity.Property(v => v.EstacionServicio).HasMaxLength(150);
            entity.Property(v => v.ComprobanteCompra).HasMaxLength(150);
            entity.Property(v => v.PrecioLitroUsd).HasPrecision(18, 4);
            entity.Property(v => v.ActivoCodigo).HasMaxLength(30);
            entity.Property(v => v.ActivoEtiqueta).HasMaxLength(150);
            entity.Property(v => v.ResponsableNombre).HasMaxLength(150);
            entity.Property(v => v.MotivoAnulacion).HasMaxLength(500);
            entity.Property(v => v.Notas).HasMaxLength(500);
            entity.Property(v => v.Litros).HasColumnType("decimal(18,2)").IsRequired();
            entity.Property(v => v.Lectura).HasColumnType("decimal(18,2)");
            entity.Property(v => v.ConsumoPorUnidad).HasColumnType("decimal(18,2)");
            entity.Property(v => v.PromedioHistorico).HasColumnType("decimal(18,2)");

            entity.Ignore(v => v.EstadoTexto);
            entity.Ignore(v => v.UnidadLectura);
            entity.Ignore(v => v.LitrosTexto);
            entity.Ignore(v => v.LecturaTexto);
            entity.Ignore(v => v.ConsumoTexto);
            entity.Ignore(v => v.PromedioTexto);
        });

        modelBuilder.Entity<RecargaCombustible>(entity =>
        {
            entity.Property(x => x.TasaBcvReferencia).HasPrecision(18, 4);
            entity.HasKey(r => r.Id);
            entity.Property(r => r.StockCombustibleNombre).HasMaxLength(150);
            entity.Property(r => r.ProveedorNombre).HasMaxLength(150);
            entity.Property(r => r.Notas).HasMaxLength(500);
            entity.Property(r => r.Litros).HasColumnType("decimal(18,2)").IsRequired();
            entity.Property(r => r.CostoTotal).HasColumnType("decimal(18,2)");

            entity.Ignore(r => r.LitrosTexto);
            entity.Ignore(r => r.CostoTexto);
            entity.Ignore(r => r.CostoPorLitro);
        });

        modelBuilder.Entity<FacturaProveedor>(entity =>
        {
            entity.Property(x => x.TasaBcvReferencia).HasPrecision(18, 4);
            entity.HasIndex(x => x.MantenimientoRegistroId).IsUnique();
            entity.HasIndex(x => x.RecargaCombustibleId).IsUnique();
            entity.HasKey(f => f.Id);
            entity.Property(f => f.NumeroDocumento).HasMaxLength(50);
            entity.Property(f => f.ProveedorNombre).HasMaxLength(150);
            entity.Property(f => f.Descripcion).HasMaxLength(500);
            entity.Property(f => f.MotivoAnulacion).HasMaxLength(500);
            entity.Property(f => f.Monto).HasColumnType("decimal(18,2)").IsRequired();

            entity.Ignore(f => f.EstaVencida);
            entity.Ignore(f => f.DiasParaVencer);
            entity.Ignore(f => f.EstadoTexto);
            entity.Ignore(f => f.MontoTexto);
            entity.Ignore(f => f.VencimientoTexto);
            entity.Ignore(f => f.PlazoTexto);

            entity.OwnsMany(f => f.Lineas, linea =>
            {
                linea.WithOwner().HasForeignKey("FacturaProveedorId");
                linea.Property<int>("Id");
                linea.HasKey("Id");
                linea.Property(x => x.DestinoTexto).HasMaxLength(150);
                linea.Property(x => x.CantidadTexto).HasMaxLength(50);
                linea.Property(x => x.PrecioUnitario).HasColumnType("decimal(18,2)");
                linea.Property(x => x.Subtotal).HasColumnType("decimal(18,2)");

                linea.Ignore(x => x.PrecioUnitarioTexto);
                linea.Ignore(x => x.SubtotalTexto);
            });
        });

        // --- Fase 4 (documentos con colección anidada) ---
        //
        // Cada método de Sql*DataSource abre un AsoDbContext nuevo (estilo desconectado del
        // resto del proyecto), así que un Update ingenuo de la cabecera NO borra los hijos
        // (Lote/Tablon, LiquidacionLinea, FacturaClienteLinea) que se quitaron del lado
        // cliente: EF no tiene con qué comparar sin un grafo rastreado. Por eso los
        // Sql*DataSource de esta fase cargan el grafo con Include/ThenInclude, hacen
        // RemoveRange de la colección vieja y recién ahí asignan la nueva. No "simplificar"
        // esos Update a la única línea que usan el resto de las entidades.

        modelBuilder.Entity<Finca>(entity =>
        {
            entity.HasKey(f => f.Id);
            entity.Property(f => f.CodigoCam).IsRequired().HasMaxLength(30);
            entity.Property(f => f.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(f => f.Dueno).IsRequired().HasMaxLength(150);
            entity.Property(f => f.Hectareas).HasColumnType("decimal(18,2)").IsRequired();
            entity.Ignore(f => f.Etiqueta);
            entity.Ignore(f => f.HectareasTexto);

            entity.OwnsMany(f => f.Lotes, lote =>
            {
                lote.WithOwner().HasForeignKey("FincaId");
                lote.HasKey(l => l.Id);
                lote.Property(l => l.Nombre).IsRequired().HasMaxLength(100);

                lote.OwnsMany(l => l.Tablones, tablon =>
                {
                    tablon.WithOwner().HasForeignKey("LoteId");
                    tablon.HasKey(t => t.Id);
                    tablon.Property(t => t.Nombre).IsRequired().HasMaxLength(100);
                });
            });
        });

        modelBuilder.Entity<Liquidacion>(entity =>
        {
            entity.Property(x => x.TasaBcvReferencia).HasPrecision(18, 4);
            entity.HasKey(l => l.Id);
            entity.Property(l => l.SujetoCodigo).HasMaxLength(30);
            entity.Property(l => l.SujetoNombre).HasMaxLength(150);
            entity.Property(l => l.MotivoAnulacion).HasMaxLength(500);

            entity.Property(l => l.RemesaIdsIncluidas)
                .HasConversion(
                    v => string.Join(",", v),
                    v => v.Length == 0
                        ? new List<int>()
                        : v.Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList())
                .Metadata.SetValueComparer(new ValueComparer<List<int>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (h, x) => System.HashCode.Combine(h, x)),
                    v => v.ToList()));

            entity.Ignore(l => l.TotalDevengos);
            entity.Ignore(l => l.TotalDeducciones);
            entity.Ignore(l => l.Neto);
            entity.Ignore(l => l.NetoTexto);
            entity.Ignore(l => l.PeriodoTexto);
            entity.Ignore(l => l.SujetoTipoTexto);
            entity.Ignore(l => l.SujetoTexto);
            entity.Ignore(l => l.EstadoTexto);

            entity.OwnsMany(l => l.Lineas, linea =>
            {
                linea.WithOwner().HasForeignKey("LiquidacionId");
                linea.Property<int>("Id");
                linea.HasKey("Id");
                linea.Property(x => x.Concepto).HasMaxLength(150);
                linea.Property(x => x.UnidadTexto).HasMaxLength(20);
                linea.Property(x => x.Cantidad).HasColumnType("decimal(19,3)");
                linea.Property(x => x.TarifaMonto).HasColumnType("decimal(22,6)");
                linea.Property(x => x.Kilometros).HasColumnType("decimal(18,2)");
                linea.Property(x => x.Monto).HasColumnType("decimal(18,2)");

                linea.Ignore(x => x.OrigenTexto);
                linea.Ignore(x => x.CantidadTexto);
                linea.Ignore(x => x.TarifaTexto);
                linea.Ignore(x => x.MontoTexto);
            });
        });

        modelBuilder.Entity<TasaBcvDia>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => new { t.OrganizacionId, t.Fecha }).IsUnique();
            entity.Property(t => t.Valor).HasPrecision(18, 4);
            entity.Property(t => t.Respaldo).HasMaxLength(500);
            entity.Ignore(t => t.Texto);
        });

        modelBuilder.Entity<TasaBcv>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Valor).HasPrecision(18, 4);
            entity.HasIndex(t => new { t.OrganizacionId, t.Fecha }).IsUnique();
            entity.Ignore(t => t.Texto);
        });

        modelBuilder.Entity<FacturaCliente>(entity =>
        {
            entity.HasKey(f => f.Id);
            entity.Property(f => f.ClienteNombre).HasMaxLength(150);
            entity.Property(f => f.MotivoAnulacion).HasMaxLength(500);
            entity.Property(f => f.EmisorRazonSocial).HasMaxLength(200);
            entity.Property(f => f.EmisorRif).HasMaxLength(15);
            entity.Property(f => f.EmisorDireccionFiscal).HasMaxLength(300);
            entity.Property(f => f.EmisorTelefono).HasMaxLength(40);
            entity.Property(f => f.EmisorCodigoCam).HasMaxLength(30);
            entity.Property(f => f.TasaBcvEmision).HasPrecision(18, 4);

            entity.Ignore(f => f.NumeroTexto);
            entity.Ignore(f => f.Total);
            entity.Ignore(f => f.Toneladas);
            entity.Ignore(f => f.TotalTexto);
            entity.Ignore(f => f.EstaVencida);
            entity.Ignore(f => f.EstadoTexto);
            entity.Ignore(f => f.EmisionTexto);
            entity.Ignore(f => f.VencimientoTexto);
            entity.Ignore(f => f.RemesasTexto);

            entity.OwnsMany(f => f.Lineas, linea =>
            {
                linea.WithOwner().HasForeignKey("FacturaClienteId");
                linea.Property<int>("Id");
                linea.HasKey("Id");
                linea.Property(x => x.FincaNombre).HasMaxLength(150);
                linea.Property(x => x.NucleoCodigo).HasMaxLength(30);
                linea.Property(x => x.Toneladas).HasColumnType("decimal(19,3)");
                linea.Property(x => x.TarifaMonto).HasColumnType("decimal(18,2)");

                linea.Ignore(x => x.Monto);
                linea.Ignore(x => x.ServicioTexto);
                linea.Ignore(x => x.RemesaTexto);
                linea.Property(x => x.CantidadFacturable).HasColumnType("decimal(19,3)");
                linea.Ignore(x => x.CantidadTexto);
                linea.Ignore(x => x.TarifaTexto);
                linea.Ignore(x => x.MontoTexto);
            });
        });

        // --- Fase 5 (evento derivado/adaptador) ---
        //
        // La tabla solo recibe Add() para CambioTurno/Mantenimiento/Nota: los demás valores del
        // enum los sintetiza SeguimientoService en vivo a partir de la Remesa (con Id=0) y nunca
        // llegan a esta fuente de datos. No sembrar datos para esos tipos derivados.

        modelBuilder.Entity<EventoOperacion>(entity =>
        {
            entity.HasKey(e => e.Id);
            // Una edición de remesa puede registrar los valores anteriores y nuevos de toda la ficha.
            entity.Property(e => e.Descripcion).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Autor).HasMaxLength(150);

            entity.Ignore(e => e.EtiquetaTipo);
            entity.Ignore(e => e.Glifo);
            entity.Ignore(e => e.FechaHoraTexto);
            entity.Ignore(e => e.OrdenCicloVida);
        });

        // ---- Fase 6: organización (núcleo) y seguridad ----

        modelBuilder.Entity<RemolqueRemesa>(entity =>
        {
            entity.ToTable("RemolquesRemesa");
            entity.HasKey(r => new { r.RemesaId, r.Posicion });
            entity.HasIndex(r => new { r.RemesaId, r.ActivoId }).IsUnique().HasFilter("[ActivoId] IS NOT NULL");
            entity.HasIndex(r => new { r.OrganizacionId, r.ActivoId });
            entity.Property(r => r.Placa).HasMaxLength(20);
            entity.HasOne<Remesa>().WithMany(r => r.Remolques).HasForeignKey(r => r.RemesaId);
            entity.HasOne<ActivoFlota>().WithMany().HasForeignKey(r => r.ActivoId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<BoletoPesaje>(entity =>
        {
            entity.HasKey(b => new { b.RemesaId, b.Unidad, b.Posicion });
            entity.Property(b => b.NumeroEntrada).HasMaxLength(30);
            entity.Property(b => b.Placa).HasMaxLength(20);
            entity.Property(b => b.Vehiculo).HasMaxLength(200);
            entity.Property(b => b.Motorista).HasMaxLength(200);
            entity.Property(b => b.Transportadora).HasMaxLength(200);
            entity.Property(b => b.OperadorBascula).HasMaxLength(150);
            entity.Property(b => b.Observaciones).HasMaxLength(500);
            entity.HasOne<Remesa>().WithMany().HasForeignKey(b => b.RemesaId);
            entity.Ignore(b => b.NetoKg);
            entity.Ignore(b => b.BrutoToneladas);
            entity.Ignore(b => b.TaraToneladas);
            entity.Ignore(b => b.NetoToneladas);
        });

        modelBuilder.Entity<FotoBoletoPesaje>(entity =>
        {
            entity.HasKey(f => new { f.RemesaId, f.Unidad, f.Posicion });
            entity.HasOne<BoletoPesaje>().WithMany().HasForeignKey(f => new { f.RemesaId, f.Unidad, f.Posicion });
        });

        modelBuilder.Entity<NucleoColaborador>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.HasIndex(n => new { n.OrganizacionId, n.CodigoCam }).IsUnique();
            entity.Property(n => n.CodigoCam).HasMaxLength(30);
            entity.Property(n => n.Nombre).HasMaxLength(150);
            entity.Ignore(n => n.Etiqueta);
        });

        modelBuilder.Entity<Organizacion>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Codigo).IsRequired().HasMaxLength(20);
            entity.Property(o => o.CodigoCam).IsRequired().HasMaxLength(30);
            entity.Property(o => o.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(o => o.RazonSocial).HasMaxLength(200);
            entity.Property(o => o.Rif).HasMaxLength(15);
            entity.Property(o => o.DireccionFiscal).HasMaxLength(300);
            entity.Property(o => o.Telefono).HasMaxLength(40);
            entity.HasIndex(o => o.Codigo).IsUnique();

            entity.Ignore(o => o.Etiqueta);
            entity.Ignore(o => o.EstadoTexto);
        });

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.NombreUsuario).IsRequired().HasMaxLength(60);
            entity.Property(u => u.NombreCompleto).IsRequired().HasMaxLength(150);
            entity.Property(u => u.PasswordHash).IsRequired().HasMaxLength(120);
            entity.Property(u => u.PasswordSalt).IsRequired().HasMaxLength(60);

            // Único en todo el sistema, no por organización: al autenticar todavía no se sabe
            // a qué núcleo pertenece quien escribe, así que un nombre repetido sería ambiguo.
            entity.HasIndex(u => u.NombreUsuario).IsUnique();

            entity.Ignore(u => u.RolTexto);
            entity.Ignore(u => u.EstadoTexto);
        });

        modelBuilder.Entity<PermisoUsuario>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Permiso).IsRequired().HasMaxLength(80);
            entity.Property(p => p.UsuarioNombre).HasMaxLength(60);
            entity.HasIndex(p => new { p.UsuarioId, p.Permiso }).IsUnique();

            entity.Ignore(p => p.EfectoTexto);
        });

        modelBuilder.Entity<PeticionCambio>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Permiso).IsRequired().HasMaxLength(80);
            entity.Property(p => p.Accion).IsRequired().HasMaxLength(120);
            entity.Property(p => p.TipoEntidad).HasMaxLength(60);
            entity.Property(p => p.EntidadId).HasMaxLength(60);
            entity.Property(p => p.EntidadDescripcion).HasMaxLength(300);
            entity.Property(p => p.Motivo).IsRequired().HasMaxLength(500);
            entity.Property(p => p.SolicitadoPorNombre).HasMaxLength(150);
            entity.Property(p => p.ResueltoPorNombre).HasMaxLength(150);
            entity.Property(p => p.ComentarioResolucion).HasMaxLength(500);

            entity.Ignore(p => p.EstaPendiente);
            entity.Ignore(p => p.EstadoTexto);
            entity.Ignore(p => p.Resumen);
        });

        // ---- Fase 8: flujo de compras (requisición y orden de compra) ----
        //
        // Mismas dos entidades "documento con líneas" que la Fase 4: Include/ThenInclude +
        // RemoveRange antes de reasignar, por el mismo motivo (ver la nota de esa fase arriba).

        modelBuilder.Entity<Requisicion>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.MotivoAnulacion).HasMaxLength(500);

            entity.Ignore(r => r.EstadoTexto);
            entity.Ignore(r => r.LineasTexto);

            entity.OwnsMany(r => r.Lineas, linea =>
            {
                linea.WithOwner().HasForeignKey("RequisicionId");
                linea.Property<int>("Id");
                linea.HasKey("Id");
                linea.Property(x => x.TipoLubricante).HasMaxLength(20);
                linea.Property(x => x.ClaseLubricante).HasMaxLength(20);
                linea.Property(x => x.ArticuloCodigo).HasMaxLength(30);
                linea.Property(x => x.ArticuloNombre).HasMaxLength(150);
                linea.Property(x => x.ActivoEtiqueta).HasMaxLength(150);
                linea.Property(x => x.UnidadTexto).HasMaxLength(20);
                linea.Property(x => x.Cantidad).HasColumnType("decimal(18,2)");

                linea.Ignore(x => x.TipoInsumoTexto);
                linea.Ignore(x => x.DestinoTexto);
                linea.Ignore(x => x.UnidadDestinoTexto);
                linea.Ignore(x => x.CantidadTexto);
            });
        });

        modelBuilder.Entity<CotizacionProveedor>(entity =>
        {
            entity.Property(x => x.TasaBcvReferencia).HasPrecision(18, 4);
            entity.HasKey(c => c.Id);
            entity.Property(c => c.ProveedorNombre).HasMaxLength(150);
            entity.Property(c => c.Notas).HasMaxLength(500);

            entity.Ignore(c => c.MontoTotal);
            entity.Ignore(c => c.MontoTexto);

            entity.OwnsMany(c => c.Lineas, linea =>
            {
                linea.WithOwner().HasForeignKey("CotizacionProveedorId");
                linea.Property<int>("Id");
                linea.HasKey("Id");
                linea.Property(x => x.TipoLubricante).HasMaxLength(20);
                linea.Property(x => x.ArticuloCodigo).HasMaxLength(30);
                linea.Property(x => x.ArticuloNombre).HasMaxLength(150);
                linea.Property(x => x.ActivoEtiqueta).HasMaxLength(150);
                linea.Property(x => x.UnidadTexto).HasMaxLength(20);
                linea.Property(x => x.Cantidad).HasColumnType("decimal(18,2)");
                linea.Property(x => x.PrecioUnitario).HasColumnType("decimal(18,2)");

                linea.Property(x => x.MarcaLubricanteNombre).HasMaxLength(100);
                linea.Property(x => x.ClaseLubricante).HasMaxLength(20);
                linea.Property(x => x.Presentacion).HasMaxLength(20);
                linea.Property(x => x.LitrosPorEnvase).HasColumnType("decimal(18,2)");
                linea.Property(x => x.Unidades).HasColumnType("decimal(18,2)");

                linea.Ignore(x => x.Subtotal);
                linea.Ignore(x => x.TipoInsumoTexto);
                linea.Ignore(x => x.EsCombustible);
                linea.Ignore(x => x.EsDiesel);
                linea.Ignore(x => x.EsLubricante);
                linea.Ignore(x => x.DestinoTexto);
                linea.Ignore(x => x.UnidadDestinoTexto);
                linea.Ignore(x => x.CantidadTexto);
                linea.Ignore(x => x.UnidadesTexto);
                linea.Ignore(x => x.PrecioUnitarioTexto);
                linea.Ignore(x => x.SubtotalTexto);
            });
        });

        modelBuilder.Entity<OrdenCompra>(entity =>
        {
            entity.Property(x => x.TasaBcvReferencia).HasPrecision(18, 4);
            entity.HasKey(o => o.Id);
            entity.Property(o => o.ProveedorNombre).HasMaxLength(150);
            entity.Property(o => o.Notas).HasMaxLength(500);
            entity.Property(o => o.MotivoAnulacion).HasMaxLength(500);
            entity.Property(o => o.MontoCotizado).HasColumnType("decimal(18,2)");

            entity.Ignore(o => o.MontoTotal);
            entity.Ignore(o => o.MontoTotalTexto);
            entity.Ignore(o => o.MontoCotizadoTexto);
            entity.Ignore(o => o.LineasTexto);
            entity.Ignore(o => o.EstadoTexto);
            entity.Ignore(o => o.TieneRecepcionActiva);

            entity.OwnsMany(o => o.Lineas, linea =>
            {
                linea.WithOwner().HasForeignKey("OrdenCompraId");
                linea.Property<int>("Id");
                linea.HasKey("Id");
                linea.Property(x => x.TipoLubricante).HasMaxLength(20);
                linea.Property(x => x.ArticuloCodigo).HasMaxLength(30);
                linea.Property(x => x.ArticuloNombre).HasMaxLength(150);
                linea.Property(x => x.ActivoEtiqueta).HasMaxLength(150);
                linea.Property(x => x.UnidadTexto).HasMaxLength(20);
                linea.Property(x => x.Cantidad).HasColumnType("decimal(18,2)");
                linea.Property(x => x.PrecioUnitario).HasColumnType("decimal(18,2)");

                linea.Property(x => x.MarcaLubricanteNombre).HasMaxLength(100);
                linea.Property(x => x.ClaseLubricante).HasMaxLength(20);
                linea.Property(x => x.Presentacion).HasMaxLength(20);
                linea.Property(x => x.LitrosPorEnvase).HasColumnType("decimal(18,2)");
                linea.Property(x => x.Unidades).HasColumnType("decimal(18,2)");

                linea.Ignore(x => x.Subtotal);
                linea.Ignore(x => x.TipoInsumoTexto);
                linea.Ignore(x => x.EsCombustible);
                linea.Ignore(x => x.EsDiesel);
                linea.Ignore(x => x.EsLubricante);
                linea.Ignore(x => x.DestinoTexto);
                linea.Ignore(x => x.UnidadDestinoTexto);
                linea.Ignore(x => x.CantidadTexto);
                linea.Ignore(x => x.UnidadesTexto);
                linea.Ignore(x => x.PrecioUnitarioTexto);
                linea.Ignore(x => x.SubtotalTexto);
            });
        });

        // ---- Fase 12: recepción de mercancía ----
        modelBuilder.Entity<RecepcionMercancia>(entity =>
        {
            entity.Property(x => x.TasaBcvReferencia).HasPrecision(18, 4);
            entity.HasKey(r => r.Id);
            entity.Property(r => r.ProveedorNombre).HasMaxLength(150);
            entity.Property(r => r.RecibidoPor).HasMaxLength(150);
            entity.Property(r => r.Notas).HasMaxLength(500);
            entity.Property(r => r.MotivoAnulacion).HasMaxLength(500);

            entity.Ignore(r => r.EstadoTexto);
            entity.Ignore(r => r.LineasTexto);

            entity.OwnsMany(r => r.Lineas, linea =>
            {
                linea.WithOwner().HasForeignKey("RecepcionMercanciaId");
                linea.Property<int>("Id");
                linea.HasKey("Id");
                linea.Property(x => x.TipoLubricante).HasMaxLength(20);
                linea.Property(x => x.ArticuloCodigo).HasMaxLength(30);
                linea.Property(x => x.ArticuloNombre).HasMaxLength(150);
                linea.Property(x => x.ActivoEtiqueta).HasMaxLength(150);
                linea.Property(x => x.UbicacionArticulo).HasMaxLength(50);
                linea.Property(x => x.StockCombustibleNombre).HasMaxLength(150);
                linea.Property(x => x.UnidadTexto).HasMaxLength(20);
                linea.Property(x => x.CantidadPedida).HasColumnType("decimal(18,2)");
                linea.Property(x => x.CantidadRecibida).HasColumnType("decimal(18,2)");

                linea.Property(x => x.LubricanteNombre).HasMaxLength(150);
                linea.Property(x => x.MarcaLubricanteNombre).HasMaxLength(100);
                linea.Property(x => x.ClaseLubricante).HasMaxLength(20);
                linea.Property(x => x.Presentacion).HasMaxLength(40);
                linea.Property(x => x.PrecioUnitario).HasColumnType("decimal(18,2)");

                linea.OwnsMany(x => x.DestinosCombustible, destino =>
                {
                    destino.ToTable("DestinosRecepcionCombustible");
                    destino.WithOwner().HasForeignKey("RecepcionMercanciaLineaId");
                    destino.HasKey("RecepcionMercanciaLineaId", nameof(DestinoRecepcionCombustible.StockId));
                    destino.Property(x => x.Nombre).HasMaxLength(150);
                    destino.Property(x => x.Litros).HasPrecision(18, 2);
                    destino.HasOne<StockCombustible>().WithMany().HasForeignKey(x => x.StockId).OnDelete(DeleteBehavior.NoAction);
                });

                linea.Ignore(x => x.EsCombustible);
                linea.Ignore(x => x.EsDiesel);
                linea.Ignore(x => x.EsLubricante);
                linea.Ignore(x => x.EsRepuesto);
                linea.Ignore(x => x.TipoInsumoTexto);
                linea.Ignore(x => x.DestinoTexto);
                linea.Ignore(x => x.CantidadPedidaTexto);
                linea.Ignore(x => x.CantidadRecibidaTexto);
                linea.Ignore(x => x.DiferenciaTexto);
            });
        });

        // --- Fase 15 (libro de banco) ---
        //
        // Documentos planos, sin colecciones: no hace falta SqlAgregadoDataSource ni Include.
        // Como en el resto de las tablas planas, las relaciones son int sueltos (CuentaId,
        // OrigenId, ContraparteId) sin clave foránea real: la integridad es de la aplicación y
        // cada asiento lleva su snapshot de texto (CuentaNombre).

        modelBuilder.Entity<CuentaBancaria>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Nombre).IsRequired().HasMaxLength(120);
            entity.Property(c => c.Banco).HasMaxLength(120);
            entity.Property(c => c.NumeroCuenta).HasMaxLength(40);
            entity.Property(c => c.Moneda).IsRequired().HasMaxLength(10);
            entity.Property(c => c.Notas).HasMaxLength(500);
            entity.Property(c => c.SaldoInicial).HasColumnType("decimal(18,2)").IsRequired();

            entity.Ignore(c => c.TipoTexto);
            entity.Ignore(c => c.EstadoTexto);
            entity.Ignore(c => c.NombreConMoneda);
            entity.Ignore(c => c.SaldoActual);
            entity.Ignore(c => c.SaldoActualTexto);
            entity.Ignore(c => c.SaldoInicialTexto);
            entity.Ignore(c => c.AperturaTexto);
            entity.Ignore(c => c.DetalleTexto);
        });

        modelBuilder.Entity<MovimientoBanco>(entity =>
        {
            entity.Property(m => m.ImporteDocumento).HasPrecision(18, 2);
            entity.Property(m => m.ImporteEsperado).HasPrecision(18, 2);
            entity.Property(m => m.TasaBcvAplicada).HasPrecision(18, 4);
            entity.Property(m => m.Comprobante).HasMaxLength(500);
            entity.Property(m => m.RespaldoMonedaDocumento).HasMaxLength(500);
            entity.Property(m => m.MotivoDiferencia).HasMaxLength(500);
            entity.HasKey(m => m.Id);
            entity.Property(m => m.CuentaNombre).HasMaxLength(120);
            entity.Property(m => m.Concepto).IsRequired().HasMaxLength(300);
            entity.Property(m => m.Referencia).HasMaxLength(60);
            entity.Property(m => m.MotivoAnulacion).HasMaxLength(500);
            entity.Property(m => m.Monto).HasColumnType("decimal(18,2)").IsRequired();

            // El extracto siempre se pide por cuenta y fecha; sin esto cada apertura de la
            // pantalla haría un recorrido completo de la tabla, que es la que más crece.
            entity.HasIndex(m => new { m.CuentaId, m.Fecha });

            // La consulta del anti-doble-asiento: antes de escribir un cobro o un pago se
            // comprueba que ese documento no tenga ya el suyo.
            entity.HasIndex(m => new { m.Origen, m.OrigenId });
            entity.HasIndex(m => new { m.OrganizacionId, m.OrigenId }, "IX_MovimientosBanco_ValeCompraCombustible")
                .IsUnique().HasFilter($"[Origen] = {(int)OrigenMovimiento.ValeCompraCombustible} AND [OrigenId] IS NOT NULL");

            entity.Ignore(m => m.Efecto);
            entity.Ignore(m => m.EsDerivado);
            entity.Ignore(m => m.TipoTexto);
            entity.Ignore(m => m.MontoTexto);
            entity.Ignore(m => m.EntradaTexto);
            entity.Ignore(m => m.SalidaTexto);
            entity.Ignore(m => m.FechaTexto);
            entity.Ignore(m => m.SaldoCorrido);
            entity.Ignore(m => m.SaldoCorridoTexto);
            entity.Ignore(m => m.EstadoTexto);
            entity.Ignore(m => m.CategoriaTexto);
            entity.Ignore(m => m.OrigenTexto);
            entity.Ignore(m => m.DocumentoTexto);
            entity.Ignore(m => m.ConciliacionTexto);
        });

        modelBuilder.Entity<RegistroAuditoria>(entity =>
        {
            entity.Property(r => r.FechaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(r => r.UsuarioNombre).HasMaxLength(150);
            entity.Property(r => r.Accion).HasMaxLength(16);
            entity.Property(r => r.Entidad).HasMaxLength(128);
            entity.Property(r => r.Registro).HasMaxLength(450);
            entity.HasIndex(r => new { r.OrganizacionId, r.FechaUtc, r.Id });
        });
        modelBuilder.Entity<RegistroRespaldo>(entity =>
        {
            entity.Property(r => r.UsuarioNombre).HasMaxLength(150);
            entity.Property(r => r.Equipo).HasMaxLength(128);
            entity.Property(r => r.Archivo).HasMaxLength(1024);
            entity.Property(r => r.Error).HasMaxLength(500);
            entity.HasIndex(r => new { r.FechaUtc, r.Id });
        });

        // SQL Server requiere una escritura sin OUTPUT directo en tablas con triggers.
        foreach (var entidad in modelBuilder.Model.GetEntityTypes())
        {
            if (entidad.GetTableName() is { } tabla && TablasBitacora.Incluye(tabla))
                entidad.UseSqlOutputClause(false);
        }

        AplicarFiltroDeOrganizacion(modelBuilder);
    }

    /// <summary>
    /// Aísla los núcleos: ninguna consulta devuelve filas de otra organización, sin que las
    /// fuentes de datos ni los ViewModels tengan que acordarse de filtrar.
    ///
    /// Recorre el modelo en vez de listar las entidades una por una, así una entidad nueva que
    /// implemente <see cref="IDeOrganizacion"/> queda aislada por el solo hecho de existir.
    /// Es fail-closed: sin ámbito fijado no se ve nada, en vez de verse todo.
    ///
    /// Para saltarlo hay que pedirlo explícitamente con <c>IgnoreQueryFilters()</c>, y hoy eso
    /// solo pasa en el login y en el selector de organizaciones del Desarrollador.
    /// </summary>
    private void AplicarFiltroDeOrganizacion(ModelBuilder modelBuilder)
    {
        var plantilla = typeof(AsoDbContext).GetMethod(
            nameof(FiltrarPorOrganizacion),
            BindingFlags.NonPublic | BindingFlags.Instance)!;

        foreach (var tipo in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(IDeOrganizacion).IsAssignableFrom(tipo.ClrType))
                plantilla.MakeGenericMethod(tipo.ClrType).Invoke(this, [modelBuilder]);
        }
    }

    /// <summary>
    /// El filtro en sí. Se escribe como lambda normal — y no armando el árbol de expresión a
    /// mano — porque así el compilador genera la captura de <c>_organizacionId</c> con la forma
    /// exacta que EF sabe convertir en parámetro de consulta. El modelo se compila una sola vez
    /// y el mismo modelo sirve para todas las organizaciones.
    /// </summary>
    private void FiltrarPorOrganizacion<T>(ModelBuilder modelBuilder) where T : class, IDeOrganizacion
    {
        modelBuilder.Entity<T>().HasQueryFilter(e => e.OrganizacionId == _organizacionId);
    }

    /// <summary>
    /// Estampa la organización activa en toda fila nueva que pertenezca a un núcleo. Va aquí,
    /// en un solo sitio, en vez de en los 24 <c>Sql…DataSource</c>: olvidarlo en uno solo
    /// crearía filas huérfanas que después ninguna consulta devolvería.
    /// </summary>
    public override int SaveChanges()
    {
        EstamparOrganizacion();

        var filas = base.SaveChanges();
        AnunciarSiEscribio(filas);
        return filas;
    }

    /// <summary>
    /// La variante asíncrona tiene que estampar igual. Se sobrescribe aunque hoy la capa de datos
    /// sea toda síncrona: el día que se agregue el primer <c>SaveChangesAsync</c>, sus filas
    /// nacerían con <c>OrganizacionId = 0</c> y el filtro global las haría invisibles al instante.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
                                                     CancellationToken cancellationToken = default)
    {
        EstamparOrganizacion();

        var filas = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        AnunciarSiEscribio(filas);
        return filas;
    }

    /// <summary>
    /// Avisa de la escritura para que la pantalla abierta se recargue sola (ver
    /// <see cref="CambiosDeDatos"/>). Va aquí por el mismo motivo que el estampado de arriba: es
    /// el único punto por el que pasan TODAS las escrituras de la aplicación —fuera de
    /// <c>BD/</c> nadie construye un <c>AsoDbContext</c>—, así que ninguna acción puede
    /// olvidarse de avisar, ni siquiera las que hace un servicio de dominio por su cuenta.
    ///
    /// Solo cuando la escritura llegó a la base: se llama DESPUÉS del <c>base.SaveChanges</c>,
    /// de modo que una excepción se propaga sin haber disparado ninguna recarga, y se comprueba
    /// que haya filas afectadas para no mover nada cuando no cambió nada.
    /// </summary>
    private void AnunciarSiEscribio(int filasAfectadas)
    {
        // Quien abre una transacción publica después de confirmarla.
        if (filasAfectadas > 0 && Database.CurrentTransaction is null)
            CambiosDeDatos.Publicar();
    }

    private void EstamparOrganizacion()
    {
        foreach (var entrada in ChangeTracker.Entries<IDeOrganizacion>())
        {
            if (entrada.Entity.OrganizacionId != 0)
                continue;

            if (entrada.State == EntityState.Added)
            {
                entrada.Entity.OrganizacionId = Ambito.Exigir();
                continue;
            }

            // Una MODIFICACIÓN que llega sin núcleo es el caso que dejaba filas huérfanas.
            //
            // Ninguno de los editores conserva OrganizacionId: todos construyen su resultado con
            // un `new` que copia los campos del formulario y nada más (ver
            // FincaEditorViewModel.ObtenerResultado). Esa copia llega con 0, y como el estampado
            // solo miraba las filas nuevas, el UPDATE escribía 0 encima del núcleo bueno. La fila
            // seguía en la tabla, pero el filtro global la dejaba fuera de TODA consulta: editar
            // un registro equivalía a borrarlo de la vista.
            //
            // Se recupera el valor que tenía la fila antes del cambio, y solo si no hay (la
            // entidad se adjuntó desprendida, sin pasar por la base) se cae al núcleo activo.
            // Así un update jamás mueve una fila de núcleo, ni siquiera por accidente.
            if (entrada.State == EntityState.Modified)
            {
                var original = entrada.OriginalValues.GetValue<int>(nameof(IDeOrganizacion.OrganizacionId));
                entrada.Entity.OrganizacionId = original != 0 ? original : Ambito.Exigir();
            }
        }
    }
}
