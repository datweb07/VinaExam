import { describe, expect, it } from 'vitest';
import { resolveTenantSlugFromLocation } from './api';
import { cn } from './cn';

describe('resolveTenantSlugFromLocation', () => {
  it('extracts tenant slug from /t/:slug path prefix', () => {
    expect(resolveTenantSlugFromLocation('/t/sunshine/student/exams', 'localhost')).toBe('sunshine');
    expect(resolveTenantSlugFromLocation('/t/Alpha-Center/login', 'vinaexam.onrender.com')).toBe('alpha-center');
  });

  it('extracts subdomain slug for custom domains while ignoring PaaS hosts', () => {
    expect(resolveTenantSlugFromLocation('/dashboard', 'sunshine.vinaexam.vn')).toBe('sunshine');
    expect(resolveTenantSlugFromLocation('/dashboard', 'vinaexam-web.vercel.app')).toBe('default');
    expect(resolveTenantSlugFromLocation('/dashboard', 'www.vinaexam.vn')).toBe('default');
  });
});

describe('cn utility', () => {
  it('merges conditional classes and custom design-system tokens', () => {
    expect(cn('px-2 py-1', false && 'hidden', 'px-4')).toBe('py-1 px-4');
    expect(cn('text-ds-sm', 'text-ds-lg')).toBe('text-ds-lg');
  });
});
