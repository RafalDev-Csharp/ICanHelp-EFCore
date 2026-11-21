import { effect, inject, untracked } from '@angular/core';

import { AuthService } from './auth.service';

/**
 * Ekran zakładki, który pokazuje „Zaloguj się” zamiast treści (pasek zakładek zostaje): reaguje na zalogowanie
 * (wczytaj dane) i wylogowanie (wyczyść dane poprzedniego użytkownika). Ionic trzyma widok zakładki w pamięci, więc po
 * powrocie z `/login` ekran nie powstaje od nowa. Stan początkowy pomijamy – pierwsze wczytanie robi `ionViewWillEnter`.
 * Wołać w konstruktorze ekranu (kontekst wstrzykiwania).
 */
export function onAuthChange(changed: (signedIn: boolean) => void): void {
  const auth = inject(AuthService);
  let previous: boolean | undefined;
  effect(() => {
    const signedIn = auth.isAuthenticated();
    if (previous !== undefined && previous !== signedIn) {
      untracked(() => changed(signedIn));
    }
    previous = signedIn;
  });
}
