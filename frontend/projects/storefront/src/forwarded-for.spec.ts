import { forwardedFor } from './forwarded-for';

describe('forwardedFor', () => {
  const headers = { 'x-forwarded-for': '203.0.113.1, 198.51.100.9', 'cf-connecting-ip': '203.0.113.1' };

  it('gives the API the visitor Render reports, not a proxy', () => {
    expect(forwardedFor(headers, '10.0.0.7', true)).toBe('203.0.113.1');
  });

  it('ignores that header elsewhere, where a visitor could fake it', () => {
    expect(forwardedFor(headers, '10.0.0.7', false)).toBe('203.0.113.1, 198.51.100.9, 10.0.0.7');
    expect(forwardedFor({ 'cf-connecting-ip': '1.2.3.4' }, '10.0.0.7', false)).toBe('10.0.0.7');
  });

  it('falls back to the chain when Render sends no visitor address', () => {
    expect(forwardedFor({ 'x-forwarded-for': '203.0.113.1' }, '10.0.0.7', true)).toBe('203.0.113.1, 10.0.0.7');
  });
});
