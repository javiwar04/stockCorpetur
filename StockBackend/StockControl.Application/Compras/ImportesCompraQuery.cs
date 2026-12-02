using StockControl.Domain.Entities;

namespace StockControl.Application.Compras;

internal sealed class LineaConImporte
{
    public required DetalleCompra Linea { get; init; }
    public decimal Total { get; init; }
    public decimal CantidadBase { get; init; }
}

internal static class ImportesCompraQuery
{
    // Equivalente de DetalleCompra.Total y CantidadBase para agregaciones en SQL.
    public static IQueryable<LineaConImporte> ConImportes(this IQueryable<DetalleCompra> detalles) =>
        detalles.Select(d => new LineaConImporte
        {
            Linea = d,
            Total = d.ImporteFacturado ?? (d.Cantidad * d.PrecioUnitario - d.Descuento),
            CantidadBase = d.Cantidad * d.FactorABase,
        });
}
