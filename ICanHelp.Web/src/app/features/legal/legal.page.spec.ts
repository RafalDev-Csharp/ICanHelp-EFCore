import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { copyrightLine } from './legal-content';
import { LegalPage } from './legal.page';

describe('copyrightLine', () => {
  it('shows one year in the first year and a range later', () => {
    expect(copyrightLine(new Date(2026, 10, 22))).toBe('© 2026 ICanHelp');
    expect(copyrightLine(new Date(2028, 0, 1))).toBe('© 2026–2028 ICanHelp');
  });
});

describe('LegalPage', () => {
  it('shows copyright, terms, privacy and licenses', () => {
    TestBed.configureTestingModule({ imports: [LegalPage], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(LegalPage);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    for (const id of ['copyright', 'terms', 'privacy']) {
      expect(element.querySelector(`[data-testid="legal-${id}"]`)).not.toBeNull();
    }
    expect(element.querySelector('[data-testid="copyright"]')?.textContent).toContain('Wszelkie prawa zastrzeżone');
    expect(element.querySelector('[data-testid="licenses"]')?.textContent).toContain('OpenStreetMap');
  });
});
