import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { SwUpdate } from '@angular/service-worker';
import { ToastController } from '@ionic/angular';

/** Co ile sprawdzamy nową wersję, gdy aplikacja jest otwarta. */
export const UPDATE_CHECK_INTERVAL_MS = 15 * 60_000;

/**
 * Nowa wersja po wdrożeniu. Service worker (ngsw) trzyma poprzednią wersję w pamięci – bez tego użytkownik widziałby
 * ją aż do zamknięcia wszystkich kart. Sprawdzamy przy starcie, po powrocie do aplikacji i co 15 min; gdy nowa wersja
 * jest pobrana – toast „Odśwież” (bez automatycznego przeładowania, żeby nie zgubić wpisywanego tekstu). Zepsuty cache
 * (`UNRECOVERABLE_STATE`) – przeładowanie od razu.
 */
@Injectable({ providedIn: 'root' })
export class AppUpdateService {
  private readonly updates = inject(SwUpdate, { optional: true });
  private readonly toasts = inject(ToastController);
  private readonly document = inject(DOCUMENT);
  private prompted = false;

  start(): void {
    const updates = this.updates;
    if (!updates?.isEnabled) {
      return;
    }
    updates.versionUpdates.subscribe((event) => {
      if (event.type === 'VERSION_READY') {
        void this.promptReload();
      }
    });
    updates.unrecoverable.subscribe(() => this.reload());

    const check = (): void => void updates.checkForUpdate().catch(() => undefined);
    check();
    setInterval(check, UPDATE_CHECK_INTERVAL_MS);
    this.document.addEventListener('visibilitychange', () => {
      if (this.document.visibilityState === 'visible') {
        check();
      }
    });
  }

  private async promptReload(): Promise<void> {
    if (this.prompted) {
      return;
    }
    this.prompted = true;
    const toast = await this.toasts.create({
      message: 'Jest nowa wersja aplikacji.',
      color: 'dark',
      position: 'bottom',
      buttons: [
        { text: 'Odśwież', handler: () => this.reload() },
        { text: 'Później', role: 'cancel' },
      ],
    });
    await toast.present();
  }

  private reload(): void {
    this.document.location.reload();
  }
}
