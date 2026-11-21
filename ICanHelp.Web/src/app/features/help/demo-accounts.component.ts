import { Component, inject, output, signal } from '@angular/core';
import {
  IonButton,
  IonCard,
  IonCardContent,
  IonCardHeader,
  IonCardSubtitle,
  IonCardTitle,
  IonSpinner,
  IonText,
} from '@ionic/angular';

import { AuthService } from '../../core/auth/auth.service';
import { ToastService } from '../../core/ui/toast.service';

import type { DemoAccount } from './help-content';
import { DEMO_ACCOUNTS } from './help-content';

/**
 * Konta testowe (Anna – zleca, Marek – pomaga): dane do wpisania i „Zaloguj jako …” jednym kliknięciem, żeby obejrzeć
 * aplikację bez rejestracji. Zalogowany widzi tylko dane (przełączenie konta – po wylogowaniu w „Konto”).
 * Używane w oknie pomocy i na ekranie logowania.
 */
@Component({
  selector: 'app-demo-accounts',
  templateUrl: './demo-accounts.component.html',
  styleUrls: ['./demo-accounts.component.scss'],
  imports: [IonCard, IonCardHeader, IonCardTitle, IonCardSubtitle, IonCardContent, IonButton, IonSpinner, IonText],
})
export class DemoAccountsComponent {
  private readonly toast = inject(ToastService);
  protected readonly auth = inject(AuthService);
  protected readonly accounts = DEMO_ACCOUNTS;
  /** E-mail konta, na które właśnie się logujemy. */
  protected readonly signingIn = signal<string | null>(null);

  /** Zalogowano kontem testowym – rodzic decyduje, co dalej (zamknąć okno, wrócić do `returnUrl`). */
  readonly signedIn = output<DemoAccount>();

  signInAs(account: DemoAccount): void {
    if (this.signingIn() || this.auth.isAuthenticated()) {
      return;
    }
    this.signingIn.set(account.email);
    // Błąd (np. brak danych demo w tej bazie) pokazuje interceptor.
    this.auth.signIn(account.email, account.password).subscribe({
      next: () => {
        this.signingIn.set(null);
        void this.toast.success(`Zalogowano jako ${account.name} (konto testowe).`);
        this.signedIn.emit(account);
      },
      error: () => this.signingIn.set(null),
    });
  }
}
