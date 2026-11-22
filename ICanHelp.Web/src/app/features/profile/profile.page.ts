import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSpinner,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import type { ViewWillEnter } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { mailUnreadOutline, notificationsOutline, starOutline } from 'ionicons/icons';

import { AuthService } from '../../core/auth/auth.service';
import { PushService } from '../../core/pwa/push.service';
import { BrandComponent } from '../../shared/components/brand/brand.component';
import { NotificationsBellComponent } from '../../shared/components/notifications-bell/notifications-bell.component';
import { parseApiDate } from '../../shared/pipes/time-ago.pipe';
import { SignInPromptComponent } from '../auth/sign-in-prompt.component';

import { AccountDeletionService } from './account-deletion.service';
import { AppSettingsComponent } from './app-settings.component';

/**
 * Zakładka „Konto”: dane użytkownika, powiadomienia, alerty, ustawienia aplikacji, wylogowanie i usunięcie konta
 * (`AccountDeletionService`); bez logowania – „Zaloguj się”. Moje ogłoszenia i polubione mają od F11 B własne
 * zakładki („Zlecenia”, „Ulubione”).
 */
@Component({
  selector: 'app-profile',
  templateUrl: './profile.page.html',
  styleUrls: ['./profile.page.scss'],
  imports: [
    BrandComponent,
    NotificationsBellComponent,
    DatePipe,
    RouterLink,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonIcon,
    IonLabel,
    IonNote,
    IonButton,
    IonSpinner,
    SignInPromptComponent,
    AppSettingsComponent,
  ],
})
export class ProfilePage implements ViewWillEnter {
  private readonly router = inject(Router);
  private readonly push = inject(PushService);
  private readonly accountDeletion = inject(AccountDeletionService);
  protected readonly auth = inject(AuthService);
  protected readonly loading = signal(false);
  protected readonly parseApiDate = parseApiDate;

  constructor() {
    addIcons({ mailUnreadOutline, notificationsOutline, starOutline });
  }

  /** Zakładki Ionic zostają w pamięci – dane odświeżamy przy każdym wejściu na zakładkę. */
  ionViewWillEnter(): void {
    if (!this.auth.isAuthenticated()) {
      return;
    }
    this.loading.set(true);
    this.auth.loadCurrentUser().subscribe({
      complete: () => this.loading.set(false),
      error: () => this.loading.set(false),
    });
  }

  /** Najpierw urządzenie push (`DELETE api/me/devices/{id}` wymaga jeszcze sesji), potem wylogowanie. */
  async signOut(): Promise<void> {
    await this.push.unregister();
    this.auth.signOut().subscribe(() => void this.router.navigateByUrl('/announcements', { replaceUrl: true }));
  }

  /** RODO: usunięcie konta (ostrzeżenie, hasło); po nim – jak po wylogowaniu – na „Szukaj”. */
  async deleteAccount(): Promise<void> {
    if (await this.accountDeletion.deleteAccount()) {
      void this.router.navigateByUrl('/announcements', { replaceUrl: true });
    }
  }
}
