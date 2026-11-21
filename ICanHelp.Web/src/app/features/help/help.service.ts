import { Injectable, Injector, inject } from '@angular/core';

import { ModalService } from '../../core/ui/modal.service';

import { HelpModalComponent } from './help-modal.component';

/** Okno „Jak to działa?” – z przycisku pomocy, z Konta i z zaproszenia do logowania w zakładkach. */
@Injectable({ providedIn: 'root' })
export class HelpService {
  // Okno bierzemy dopiero przy otwarciu – przycisk pomocy jest na każdym ekranie, a specs stron nie muszą wtedy
  // dostarczać `ModalController`.
  private readonly injector = inject(Injector);
  private opened = false;

  async open(): Promise<void> {
    if (this.opened) {
      return;
    }
    this.opened = true;
    try {
      await this.injector.get(ModalService).open(HelpModalComponent);
    } finally {
      this.opened = false;
    }
  }
}
