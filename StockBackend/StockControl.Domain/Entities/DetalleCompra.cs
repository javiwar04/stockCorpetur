using StockControl.Domain.Common;

namespace StockControl.Domain.Entities;

/// <summary>
/// Línea de un <see cref="DocumentoCompra"/>: un producto, la unidad y cantidad
/// compradas y su precio unitario. Es la fuente de TODAS las métricas de Fase 1.
/// </summary>
public class DetalleCompra : EntidadBase
{
    private DetalleCompra() { }

    public DetalleCompra(decimal cantidad, decimal precioUnitario, decimal descuento = 0m)
    {
        Cantidad = cantidad;
        PrecioUnitario = precioUnitario;
        Descuento = descuento;
        ImporteFacturado = decimal.Round(cantidad * precioUnitario - descuento, 2, MidpointRounding.AwayFromZero);
    }

    public int DocumentoCompraId { get; set; }
    public DocumentoCompra DocumentoCompra { get; set; } = null!;

    public int HotelId { get; set; }
    public Hotel Hotel { get; set; } = null!;

    public int ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;

    /// <summary>Unidad en la que se compró (puede diferir de la unidad base del producto).</summary>
    public int UnidadId { get; set; }
    public UnidadMedida Unidad { get; set; } = null!;

    public decimal Cantidad { get; private set; }
    public decimal PrecioUnitario { get; private set; }
    public decimal Descuento { get; private set; }

    /// <summary>Importe neto en centavos. Las líneas históricas sin este valor conservan su cálculo original.</summary>
    public decimal? ImporteFacturado { get; private set; }

    /// <summary>
    /// Factor de conversión a unidad base aplicado al momento de registrar
    /// (copia de <see cref="ConversionProducto.FactorABase"/> para inmutabilidad histórica).
    /// </summary>
    public decimal FactorABase { get; set; } = 1m;

    public decimal Total => ImporteFacturado ?? (Cantidad * PrecioUnitario - Descuento);

    /// <summary>Cantidad expresada en la unidad base del producto.</summary>
    public decimal CantidadBase => Cantidad * FactorABase;

    /// <summary>Precio por unidad base: la métrica comparable entre documentos y hoteles.</summary>
    public decimal PrecioPorUnidadBase => CantidadBase == 0 ? 0 : Total / CantidadBase;
}
