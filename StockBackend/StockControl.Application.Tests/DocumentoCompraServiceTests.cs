using StockControl.Application.Compras;
using StockControl.Application.Inventario;
using StockControl.Domain.Enums;

namespace StockControl.Application.Tests;

public class DocumentoCompraServiceTests
{
    private static CrearDocumentoCompraRequest Peticion(int hotelId = 1, string numero = "DOC-001") => new(
        new DateOnly(2026, 7, 1), numero, numero, hotelId, 1, 0, null,
        [new CrearDetalleCompraRequest(1, 1, 10, 6)]);

    [Fact]
    public async Task Crear_CalculaTotalYGuarda()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));

        var doc = await service.CrearAsync(Peticion());

        Assert.Equal(60m, doc.Total);
        Assert.Equal(EstadoDocumentoCompra.Recibido.ToString(), doc.Estado);
        Assert.Single(doc.Detalles);
    }

    [Fact]
    public async Task Crear_ConCuatroDecimales_ConservaCantidadYRedondeaPrecio()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var peticion = Peticion() with
        {
            Detalles = [new CrearDetalleCompraRequest(1, 1, 1.2345m, 6.7891m)],
        };

        var doc = await service.CrearAsync(peticion);
        var detalle = Assert.Single(doc.Detalles);

        Assert.Equal(1.2345m, detalle.Cantidad);
        Assert.Equal(6.79m, detalle.PrecioUnitario);
        Assert.Equal(8.382255m, detalle.Total);
    }

    [Theory]
    [InlineData("4.2266", "4.23")]
    [InlineData("4.2166", "4.22")]
    [InlineData("4.2250", "4.23")]
    [InlineData("1.0050", "1.01")]
    [InlineData("9.9999", "10.00")]
    [InlineData("0.0049", "0.00")]
    [InlineData("0.0050", "0.01")]
    public async Task Crear_RedondeaPrecioADosDecimalesAntesDeCalcular(string ingresado, string esperado)
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var precio = decimal.Parse(ingresado, System.Globalization.CultureInfo.InvariantCulture);
        var precioEsperado = decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture);
        var peticion = Peticion() with { Detalles = [new(1, 1, 3, precio)] };

        var doc = await service.CrearAsync(peticion);
        Assert.Equal(precioEsperado, Assert.Single(doc.Detalles).PrecioUnitario);
        Assert.Equal(3 * precioEsperado, doc.Total);
        Assert.Equal(precioEsperado, db.Detalles.Single().PrecioUnitario);
    }

    [Fact]
    public async Task Actualizar_RedondeaCadaPrecioYConservaDescuentos()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var creado = await service.CrearAsync(Peticion());
        var peticion = Peticion() with
        {
            Detalles = [new(1, 1, 3, 4.2266m, 1, 0.1234m), new(1, 1, 2, 1.0050m, 1)]
        };

        var actualizado = await service.ActualizarAsync(creado.Id, peticion);
        Assert.NotNull(actualizado);
        Assert.Equal(4.23m, actualizado.Detalles[0].PrecioUnitario);
        Assert.Equal(1.01m, actualizado.Detalles[1].PrecioUnitario);
        Assert.Equal(0.1234m, actualizado.Detalles[0].Descuento);
        Assert.Equal(14.5866m, actualizado.Total);
    }

    [Fact]
    public async Task Crear_ValidaDescuentoContraPrecioRedondeado()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var peticion = Peticion() with { Detalles = [new(1, 1, 1, 4.2249m, 1, 4.2240m)] };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CrearAsync(peticion));
        Assert.Contains("descuento", error.Message);
    }

    [Fact]
    public async Task Crear_ConHotelesPorLineaYDescuento_DistribuyeInventario()
    {
        using var db = TestDb.Crear();
        var user = new CurrentUserFake(esAdmin: true);
        var service = new DocumentoCompraService(db, user);
        var inventario = new InventarioService(db, user);
        var peticion = new CrearDocumentoCompraRequest(
            new DateOnly(2026, 7, 1), "MIX-001", "PED-MIX-001", 1, 1, 0, null,
            [
                new CrearDetalleCompraRequest(1, 1, 10, 6, 1, 5),
                new CrearDetalleCompraRequest(1, 1, 4, 7, 2, 3),
            ]);

        var doc = await service.CrearAsync(peticion);

        Assert.Equal("Varios", doc.HotelNombre);
        Assert.Equal(80m, doc.Total);
        Assert.Equal(55m, doc.Detalles[0].Total);
        Assert.Equal(25m, doc.Detalles[1].Total);
        Assert.Equal(10m, Assert.Single(await inventario.ExistenciasAsync(1)).Existencia);
        Assert.Equal(4m, Assert.Single(await inventario.ExistenciasAsync(2)).Existencia);
    }

    [Fact]
    public async Task Crear_ConMasDeCuatroDecimales_Falla()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var peticion = Peticion() with
        {
            Detalles = [new CrearDetalleCompraRequest(1, 1, 1.23456m, 6m)],
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CrearAsync(peticion));
        Assert.Contains("maximo 4 decimales", error.Message);
    }

    [Fact]
    public async Task Crear_Borrador_NoCuentaEnInventarioHastaRecibir()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var inventario = new InventarioService(db, new CurrentUserFake(esAdmin: true));
        var peticion = Peticion() with { Estado = EstadoDocumentoCompra.Borrador.ToString() };

        var doc = await service.CrearAsync(peticion);

        Assert.Equal(EstadoDocumentoCompra.Borrador.ToString(), doc.Estado);
        Assert.Empty(await inventario.ExistenciasAsync(1));

        var recibido = await service.RecibirAsync(doc.Id);

        Assert.NotNull(recibido);
        Assert.Equal(EstadoDocumentoCompra.Recibido.ToString(), recibido!.Estado);
        Assert.Equal(10m, Assert.Single(await inventario.ExistenciasAsync(1)).Existencia);
    }

    [Fact]
    public async Task Anular_ExcluyeDocumentoDelInventario()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var inventario = new InventarioService(db, new CurrentUserFake(esAdmin: true));
        var doc = await service.CrearAsync(Peticion());

        Assert.Equal(10m, Assert.Single(await inventario.ExistenciasAsync(1)).Existencia);

        var anulado = await service.AnularAsync(doc.Id);

        Assert.NotNull(anulado);
        Assert.Equal(EstadoDocumentoCompra.Anulado.ToString(), anulado!.Estado);
        Assert.Empty(await inventario.ExistenciasAsync(1));
    }

    [Fact]
    public async Task Crear_NumeroDuplicadoEnMismoHotel_Falla()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        await service.CrearAsync(Peticion());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CrearAsync(Peticion()));
    }

    [Fact]
    public async Task Crear_MismoNumeroEnOtroHotel_EsValido()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        await service.CrearAsync(Peticion(hotelId: 1));

        var doc = await service.CrearAsync(Peticion(hotelId: 2));
        Assert.Equal(2, doc.HotelId);
    }

    [Fact]
    public async Task Digitador_NoPuedeCrearEnHotelAjeno()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(hoteles: 2));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CrearAsync(Peticion(hotelId: 1)));
    }

    [Fact]
    public async Task Digitador_SoloListaSusHoteles()
    {
        using var db = TestDb.Crear();
        TestDb.AgregarCompra(db, 1, "H1-001", new DateOnly(2026, 7, 1), 10, 6);
        TestDb.AgregarCompra(db, 2, "H2-001", new DateOnly(2026, 7, 1), 5, 6);

        var service = new DocumentoCompraService(db, new CurrentUserFake(hoteles: 2));
        var docs = await service.ListarAsync(new FiltroDocumentos(null, null, null, null, null));

        Assert.Single(docs);
        Assert.Equal("H2-001", docs[0].NumeroDocumento);
    }

    [Fact]
    public async Task Crear_SinConversionConfigurada_Falla()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        // Unidad 99 no existe como conversión del producto 1.
        var peticion = new CrearDocumentoCompraRequest(
            new DateOnly(2026, 7, 1), "DOC-X", "PED-X", 1, 1, 0, null,
            [new CrearDetalleCompraRequest(1, 99, 10, 6)]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CrearAsync(peticion));
    }

    [Fact]
    public async Task Crear_CopiaElFactorDeConversionDelMomento()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        // Compra en cajas (unidad 2, factor 25).
        var peticion = new CrearDocumentoCompraRequest(
            new DateOnly(2026, 7, 1), "DOC-CAJA", "PED-CAJA", 1, 1, 0, null,
            [new CrearDetalleCompraRequest(1, 2, 2, 150)]);

        await service.CrearAsync(peticion);

        var detalle = db.Detalles.Single(d => d.DocumentoCompra.NumeroDocumento == "DOC-CAJA");
        Assert.Equal(25m, detalle.FactorABase);
        Assert.Equal(50m, detalle.CantidadBase);
        Assert.Equal(6m, detalle.PrecioPorUnidadBase);
    }

    [Fact]
    public async Task Actualizar_ReemplazaLineasYRecalcula()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var creado = await service.CrearAsync(Peticion());

        var actualizado = await service.ActualizarAsync(creado.Id, new CrearDocumentoCompraRequest(
            new DateOnly(2026, 7, 2), "DOC-001", "PED-001-ACT", 1, 1, 0, "corregido",
            [new CrearDetalleCompraRequest(1, 1, 8, 6)]));

        Assert.NotNull(actualizado);
        Assert.Equal(48m, actualizado!.Total);
        Assert.Single(actualizado.Detalles);
        Assert.Equal(1, db.Detalles.Count()); // las líneas viejas no quedan huérfanas
    }

    [Fact]
    public async Task Actualizar_DocumentoAnulado_Falla()
    {
        using var db = TestDb.Crear();
        var service = new DocumentoCompraService(db, new CurrentUserFake(esAdmin: true));
        var creado = await service.CrearAsync(Peticion());
        await service.AnularAsync(creado.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ActualizarAsync(creado.Id, Peticion()));
    }

    [Fact]
    public async Task Eliminar_DigitadorHotelAjeno_Falla()
    {
        using var db = TestDb.Crear();
        var doc = TestDb.AgregarCompra(db, 1, "H1-DEL", new DateOnly(2026, 7, 1), 10, 6);

        var service = new DocumentoCompraService(db, new CurrentUserFake(hoteles: 2));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EliminarAsync(doc.Id));
    }
}
