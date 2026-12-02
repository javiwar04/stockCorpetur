import Decimal from 'decimal.js-light';
import type { LineaNueva } from './types';

// Dos valores decimal(18,4) pueden producir 36 cifras antes de redondear.
const DecimalCompra = Decimal.clone({ precision: 40, rounding: Decimal.ROUND_HALF_UP });
const formatoQuetzales = new Intl.NumberFormat('es-GT', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export function importeLinea(linea: Pick<LineaNueva, 'cantidad' | 'precioUnitario' | 'descuento'>) {
  const bruto = new DecimalCompra(linea.cantidad || 0).times(linea.precioUnitario || 0);
  const neto = bruto.minus(linea.descuento || 0);
  return {
    descuentoExcesivo: neto.isNegative(),
    total: neto.isNegative() ? new DecimalCompra(0) : neto.toDecimalPlaces(2),
  };
}

export function importesDocumento(lineas: LineaNueva[]) {
  const importes = lineas.map(importeLinea);
  const total = importes.reduce((suma, linea) => suma.plus(linea.total), new DecimalCompra(0));
  return { importes, total };
}

export function quetzales(importe: number | Decimal) {
  const valor = typeof importe === 'number' ? importe : importe.toFixed(2) as Intl.StringNumericLiteral;
  return `Q${formatoQuetzales.format(valor)}`;
}
