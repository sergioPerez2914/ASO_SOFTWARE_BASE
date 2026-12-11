using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Reglas de negocio del catálogo de flota. Regla de oro: las validaciones viven aquí, no en
/// los botones. Las transiciones devuelven una copia actualizada porque los modelos no
/// notifican cambios (la lista reemplaza el elemento).
/// </summary>
public sealed class FlotaService
{
    private readonly IActivoFlotaDataSource _activos;
    private readonly IRemesaDataSource _remesas;
    private readonly IMantenimientoRegistroDataSource _mantenimientos;
    private readonly IValeCombustibleDataSource? _vales;
    private readonly ISesionActual _sesion;

    public FlotaService(IActivoFlotaDataSource activos,
                        IRemesaDataSource remesas,
                        IMantenimientoRegistroDataSource mantenimientos,
                        IValeCombustibleDataSource? vales,
                        ISesionActual sesion)
    {
        _activos = activos;
        _remesas = remesas;
        _mantenimientos = mantenimientos;
        _vales = vales;
        _sesion = sesion;
    }

    public ActivoFlota Agregar(ActivoFlota activo)
    {
        if (!_sesion.Puede(Permisos.Flota.Crear))
            throw new InvalidOperationException("No tienes permiso para dar de alta activos de flota.");

        Validar(activo);
        return _activos.Add(activo);
    }

    public ActivoFlota Actualizar(ActivoFlota activo, ActivoFlota original)
    {
        if (!_sesion.Puede(Permisos.Flota.Editar))
            throw new InvalidOperationException("No tienes permiso para editar activos de flota.");

        Validar(activo);
        return _activos.ActualizarFicha(activo, original);
    }

    /// <summary>El estado es situación operativa, no dato de ficha: se cambia por comando.</summary>
    public ActivoFlota CambiarEstado(ActivoFlota activo, EstadoActivo nuevoEstado)
    {
        if (activo.Estado == nuevoEstado)
            throw new InvalidOperationException($"El activo ya está {activo.EstadoTexto.ToLowerInvariant()}.");

        if (!_sesion.Puede(Permisos.Flota.CambiarEstado))
            throw new InvalidOperationException("No tienes permiso para cambiar el estado de un activo de flota.");

        var actualizado = activo.Clonar();
        actualizado.Estado = nuevoEstado;
        _activos.CambiarEstado(activo.Id, nuevoEstado);
        return actualizado;
    }

    /// <summary>
    /// Historial de uso, descendente por fecha. Transporte: derivado de las remesas de
    /// Operaciones con su recorrido en kilómetros (incluidas las anuladas). Máquinas:
    /// lecturas de horómetro capturadas con los mantenimientos. A ambos se suman los vales de
    /// combustible confirmados, que son la fuente más frecuente de lecturas del instrumento
    /// (el historial de lecturas por instrumento se consulta en Telemetría).
    /// </summary>
    public IReadOnlyList<UsoActivoItem> ObtenerHistorialUso(ActivoFlota activo)
    {
        var items = activo.EsTransporte
            ? _remesas.GetAll()
                .Where(r => r.VehiculoId == activo.Id)
                .Select(r => new UsoActivoItem
                {
                    Fecha = r.InicioCarga,
                    Titulo = $"Remesa Nº {r.Id} — {r.FincaNombre}",
                    Detalle = (r.KilometrosRecorridos is not null
                                  ? $"Recorrido {r.KilometrosTexto}"
                                  : "Recorrido sin registrar") +
                              (r.PesoNetoT is { } neto ? $" · Neto {neto:N2} t" : string.Empty),
                    Remesa = r
                })
            : _mantenimientos.GetByActivo(activo.Id)
                .Where(m => m.LecturaUso is not null)
                .Select(m => new UsoActivoItem
                {
                    Fecha = m.Fecha,
                    Titulo = "Lectura de horómetro",
                    Detalle = $"{m.LecturaUso:N0} h — registrada con mantenimiento {m.TipoTexto.ToLowerInvariant()}"
                });

        var despachos = _vales?.GetByActivo(activo.Id)
            .Where(v => v.Estado == EstadoVale.Confirmado)
            .Select(v => new UsoActivoItem
            {
                Fecha = v.Fecha,
                Titulo = "Vale de combustible",
                Detalle = $"{v.LitrosTexto} · lectura {v.LecturaTexto}" +
                          (v.ConsumoPorUnidad is not null ? $" · {v.ConsumoTexto}" : string.Empty) +
                          (v.AlertaConsumo ? " · consumo alto" : string.Empty)
            }) ?? [];

        return [.. items.Concat(despachos).OrderByDescending(i => i.Fecha)];
    }

    private void Validar(ActivoFlota activo)
    {
        if (string.IsNullOrWhiteSpace(activo.Codigo))
            throw new InvalidOperationException("El activo debe tener un código interno.");

        var duplicado = _activos.GetAll().Any(a =>
            a.Id != activo.Id &&
            string.Equals(a.Codigo, activo.Codigo, StringComparison.OrdinalIgnoreCase));
        if (duplicado)
            throw new InvalidOperationException($"Ya existe un activo con el código {activo.Codigo}.");

        if (activo.EsTransporte && string.IsNullOrWhiteSpace(activo.Placa))
            throw new InvalidOperationException("Una unidad de transporte debe tener placa.");

        if (activo.Anio != 0 && (activo.Anio < 1980 || activo.Anio > DateTime.Today.Year + 1))
            throw new InvalidOperationException($"El año debe estar entre 1980 y {DateTime.Today.Year + 1}.");
    }
}

/// <summary>Fila del historial de uso de un activo. <see cref="Remesa"/> viene solo en transporte.</summary>
public sealed class UsoActivoItem
{
    public required DateTime Fecha { get; init; }
    public required string Titulo { get; init; }
    public required string Detalle { get; init; }
    public Remesa? Remesa { get; init; }

    public string FechaTexto => Fecha.ToString("dd/MM/yyyy HH:mm");
    public bool TieneRemesa => Remesa is not null;
}
