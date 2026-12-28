import { describe, expect, it } from 'vitest';
import { VINAEXAM_PARENT, VINAEXAM_SUBSIDIARIES } from './ecosystem';

describe('VinaExam ecosystem config', () => {
  it('defines VinaExam as the parent node and three subsidiary units', () => {
    expect(VINAEXAM_PARENT.name).toBe('VinaExam');
    expect(VINAEXAM_PARENT.logoSrc).toBe('/logo/logo-2-icon.png');
    expect(VINAEXAM_SUBSIDIARIES.map((unit) => unit.id)).toEqual([
      'vinaflash',
      'vinamentor',
      'vinacareer',
    ]);
  });

  it('exposes verified default Microsoft Store and Android links for VinaFlash', () => {
    const vinaFlash = VINAEXAM_SUBSIDIARIES.find((unit) => unit.id === 'vinaflash');
    expect(vinaFlash).toBeDefined();
    expect(vinaFlash?.logoSrc).toBe('/ecosystem/vinaflash-logo.png');
    expect(vinaFlash?.websiteUrl).toMatch(/^https:\/\//);

    const ms = vinaFlash?.quickLinks?.find((l) => l.id === 'microsoft');
    const android = vinaFlash?.quickLinks?.find((l) => l.id === 'android');
    expect(ms?.href).toMatch(/^https:\/\/apps\.microsoft\.com\//);
    expect(android?.href).toMatch(/^https:\/\//);
  });
});
