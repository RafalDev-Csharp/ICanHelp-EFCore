import { Component, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { IonButton } from '@ionic/angular';

import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { HelpService } from '../help/help.service';

/**
 * Zakładka wymagająca konta (Ulubione, Dodaj, Zlecenia) bez logowania: zamiast przejścia na `/login` (pasek zakładek by
 * zniknął) ekran pokazuje zaproszenie – „Zaloguj się”, „Załóż konto” (powrót na ten sam adres) i „Wypróbuj na koncie
 * testowym” (okno pomocy z kontami demo).
 */
@Component({
  selector: 'app-sign-in-prompt',
  template: `
    <app-empty-state [icon]="icon()" [heading]="heading()" [message]="message()">
      <ion-button routerLink="/login" [queryParams]="{ returnUrl: returnUrl() }">Zaloguj się</ion-button>
      <ion-button fill="outline" routerLink="/register" [queryParams]="{ returnUrl: returnUrl() }">
        Załóż konto
      </ion-button>
      <ion-button class="try-demo" fill="clear" (click)="help.open()">Wypróbuj na koncie testowym</ion-button>
    </app-empty-state>
  `,
  styles: [
    `
      ion-button {
        display: block;
        width: 100%;
        max-width: 280px;
        margin: 8px auto 0;
      }
    `,
  ],
  imports: [RouterLink, IonButton, EmptyStateComponent],
})
export class SignInPromptComponent {
  private readonly router = inject(Router);
  protected readonly help = inject(HelpService);

  readonly icon = input<string>();
  readonly heading = input.required<string>();
  readonly message = input<string>();

  /** Po zalogowaniu wracamy tutaj (adres zakładki). */
  protected returnUrl(): string {
    return this.router.url;
  }
}
