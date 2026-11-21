import { Component, DestroyRef, inject, input, signal } from '@angular/core';

import { HelpService } from './help.service';

/** Tyle ms po wejściu do aplikacji przycisk pokazuje napis i pulsuje, potem chowa się do samego „?”. */
export const HELP_INTRO_MS = 6000;

/** Gdzie stoi przycisk: `edge` – złoty języczek przy prawej krawędzi (komputer), `inline` – małe „?” w wierszu filtrów (telefon). */
export type HelpLauncherVariant = 'edge' | 'inline';

/**
 * Złoty przycisk pomocy „Jak to działa?”.
 * - `edge` (w `TabsPage`, tylko komputer ≥ 992 px): po wejściu z napisem i lekkim pulsem, po chwili albo przy pierwszym
 *   przewinięciu chowa się do „?” przy krawędzi; najechanie myszą / fokus znów pokazuje napis.
 * - `inline` (wiersz filtrów „Szukaj”, tylko telefon): okrągłe „?” obok „Blisko mnie” – nie zasłania ogłoszeń; pulsuje
 *   chwilę po wejściu.
 */
@Component({
  selector: 'app-help-launcher',
  templateUrl: './help-launcher.component.html',
  styleUrls: ['./help-launcher.component.scss'],
  host: { '[class]': 'variant()' },
})
export class HelpLauncherComponent {
  protected readonly help = inject(HelpService);
  readonly variant = input<HelpLauncherVariant>('edge');
  /** Chwila po wejściu – napis widoczny, przycisk pulsuje. Kończy ją czas albo przewinięcie. */
  protected readonly intro = signal(true);

  constructor() {
    const end = (): void => this.intro.set(false);
    const timer = setTimeout(end, HELP_INTRO_MS);
    // `scroll` z `ion-content` nie wychodzi poza shadow DOM – kółko myszy i przesunięcie palcem tak.
    const options: AddEventListenerOptions = { passive: true, once: true };
    window.addEventListener('wheel', end, options);
    window.addEventListener('touchmove', end, options);
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(timer);
      window.removeEventListener('wheel', end);
      window.removeEventListener('touchmove', end);
    });
  }
}
