import { formatearMoneda } from './moneda.pipe';

describe('formatearMoneda', () => {
  it('usa el formato peruano', () => {
    expect(formatearMoneda(1234.5)).toBe('S/\u00a01,234.50');
    expect(formatearMoneda(-0.1)).toBe('-S/\u00a00.10');
  });
});
