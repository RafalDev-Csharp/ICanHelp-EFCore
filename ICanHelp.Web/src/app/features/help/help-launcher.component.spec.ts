import { TestBed } from '@angular/core/testing';

import type { HelpLauncherVariant } from './help-launcher.component';
import { HELP_INTRO_MS, HelpLauncherComponent } from './help-launcher.component';
import { HelpService } from './help.service';

describe('HelpLauncherComponent', () => {
  const help = { open: vi.fn(() => Promise.resolve()) };

  function create(variant: HelpLauncherVariant = 'edge'): {
    host: HTMLElement;
    button: HTMLButtonElement;
    render: () => void;
  } {
    TestBed.configureTestingModule({
      imports: [HelpLauncherComponent],
      providers: [{ provide: HelpService, useValue: help }],
    });
    const fixture = TestBed.createComponent(HelpLauncherComponent);
    fixture.componentRef.setInput('variant', variant);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return { host, button: host.querySelector('button')!, render: () => fixture.detectChanges() };
  }

  beforeEach(() => {
    vi.useFakeTimers();
    help.open.mockClear();
  });

  afterEach(() => vi.useRealTimers());

  it('shows its label and pulses for a moment after entering, then tucks into the edge', () => {
    const { host, button, render } = create();
    expect(host.classList).toContain('edge');
    expect(button.classList).toContain('intro');
    expect(button.textContent).toContain('Jak to działa?');

    vi.advanceTimersByTime(HELP_INTRO_MS);
    render();

    expect(button.classList).not.toContain('intro');
  });

  it('tucks in as soon as the user scrolls', () => {
    const { button, render } = create();

    window.dispatchEvent(new Event('wheel'));
    render();

    expect(button.classList).not.toContain('intro');
  });

  it('is a small "?" when placed inline next to the filters', () => {
    const { host, button } = create('inline');

    expect(host.classList).toContain('inline');
    expect(button.textContent?.trim()).toBe('?');
    expect(button.getAttribute('aria-label')).toContain('Jak to działa?');
  });

  it('opens the help window', () => {
    const { button } = create();

    button.click();

    expect(help.open).toHaveBeenCalledTimes(1);
  });
});
