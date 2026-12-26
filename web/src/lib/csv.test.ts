import { describe, expect, it } from 'vitest';
import { csvCell, parseCsv, parseDate } from './csv';

describe('parseCsv', () => {
  it('reads quoted cells, line breaks inside them and a byte order mark', () => {
    expect(parseCsv('\uFEFFTên,Ghi chú\r\n"An, Lê","dòng 1\ndòng ""2"""\r\n\r\n')).toEqual([['Tên', 'Ghi chú'], ['An, Lê', 'dòng 1\ndòng "2"']]);
  });
  it('detects the semicolon Excel uses with Vietnamese settings', () => {
    expect(parseCsv('a;b\n1;2')).toEqual([['a', 'b'], ['1', '2']]);
  });
});

describe('parseDate', () => {
  it('reads day-first dates and rejects impossible ones', () => {
    expect(parseDate('05/09/2015')).toBe('2015-09-05');
    expect(parseDate('2015-9-5')).toBe('2015-09-05');
    expect(parseDate('31/02/2015')).toBeNull();
    expect(parseDate('hôm qua')).toBeNull();
  });
});

describe('csvCell', () => {
  it('neutralises formulas but keeps numbers', () => {
    expect(csvCell('=1+1')).toBe(`"'=1+1"`);
    expect(csvCell(-5)).toBe('"-5"');
    expect(csvCell('a "b"')).toBe('"a ""b"""');
  });
});
