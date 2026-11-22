import { Injectable, inject } from '@angular/core';

import { UsersClient } from '../../core/api/api-client';
import { ApiCommands } from '../../core/api/api-commands';
import { AuthService } from '../../core/auth/auth.service';
import { DialogService } from '../../core/ui/dialog.service';

/** Co dzieje się po usunięciu konta – treść pytania „na pewno?” (ta sama reguła co `User.Delete` w backendzie). */
export const ACCOUNT_DELETION_WARNING =
  'Twoje dane osobowe (imię i nazwisko, kontakt, opis), alerty i powiadomienia zostaną usunięte, otwarte ogłoszenia – ' +
  'anulowane, a oczekujące oferty – wycofane. Zakończone zlecenia, oceny i wiadomości zostaną w historii drugiej ' +
  'strony jako „Konto usunięte”. Tego nie da się cofnąć.';

/**
 * Usunięcie konta (RODO): ostrzeżenie → hasło → `DELETE api/users/me` → koniec sesji na tym urządzeniu (push
 * wyrejestruje się sam po wylogowaniu). Błąd (złe hasło, trwające zlecenie) pokazuje interceptor – wtedy `false`.
 */
@Injectable({ providedIn: 'root' })
export class AccountDeletionService {
  private readonly users = inject(UsersClient);
  private readonly dialogs = inject(DialogService);
  private readonly commands = inject(ApiCommands);
  private readonly auth = inject(AuthService);

  /** `true`, gdy konto zostało usunięte. */
  async deleteAccount(): Promise<boolean> {
    const confirmed = await this.dialogs.confirm({
      header: 'Usunąć konto?',
      message: ACCOUNT_DELETION_WARNING,
      confirmText: 'Usuń konto',
      cancelText: 'Anuluj',
      destructive: true,
    });
    if (!confirmed) {
      return false;
    }

    const password = await this.dialogs.prompt({
      header: 'Potwierdź hasłem',
      message: 'Wpisz hasło do swojego konta.',
      placeholder: 'Hasło',
      confirmText: 'Usuń na zawsze',
      minLength: 1,
      maxLength: 200,
      tooShortMessage: 'Wpisz hasło.',
      inputType: 'password',
    });
    if (password === null) {
      return false;
    }

    const deleted = await this.commands.run(this.users.deleteMe({ password }), 'Konto zostało usunięte.');
    if (deleted) {
      // Refresh tokeny skasował już backend – wystarczy zapomnieć sesję lokalnie (bez wołania sign-out).
      this.auth.clearSession();
    }
    return deleted;
  }
}
