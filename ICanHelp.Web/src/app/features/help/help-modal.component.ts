import { Component, inject } from '@angular/core';
import {
  IonAccordion,
  IonAccordionGroup,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import {
  addCircleOutline,
  briefcaseOutline,
  chatbubblesOutline,
  checkmarkDoneOutline,
  logoYoutube,
  notificationsOutline,
  searchOutline,
  starOutline,
} from 'ionicons/icons';

import { DemoAccountsComponent } from './demo-accounts.component';
import { HELP_FAQ, HELP_STEPS, HELP_VIDEOS } from './help-content';

/**
 * Okno „Jak to działa?”: konta testowe (logowanie jednym kliknięciem), kroki korzystania z aplikacji, filmy na YouTube
 * i najczęstsze problemy. Treść – `help-content.ts`.
 */
@Component({
  selector: 'app-help-modal',
  templateUrl: './help-modal.component.html',
  styleUrls: ['./help-modal.component.scss'],
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonContent,
    IonIcon,
    IonItem,
    IonLabel,
    IonAccordionGroup,
    IonAccordion,
    DemoAccountsComponent,
  ],
})
export class HelpModalComponent {
  // Nie `modal` – Ionic rezerwuje tę nazwę we właściwościach komponentu okna.
  private readonly modalCtrl = inject(ModalController);
  protected readonly steps = HELP_STEPS;
  protected readonly videos = HELP_VIDEOS;
  protected readonly faq = HELP_FAQ;

  constructor() {
    addIcons({
      searchOutline,
      addCircleOutline,
      chatbubblesOutline,
      briefcaseOutline,
      checkmarkDoneOutline,
      starOutline,
      notificationsOutline,
      logoYoutube,
    });
  }

  close(): void {
    void this.modalCtrl.dismiss(null, 'cancel');
  }
}
