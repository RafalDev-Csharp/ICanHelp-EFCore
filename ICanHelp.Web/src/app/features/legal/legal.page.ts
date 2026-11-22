import { Component } from '@angular/core';
import {
  IonBackButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';

import { BrandComponent } from '../../shared/components/brand/brand.component';

import { LEGAL, LEGAL_SECTIONS, LICENSES, copyrightLine } from './legal-content';

/** „Informacje prawne” (`/about`, publiczne): prawa autorskie, zasady, prywatność, licencje. Treść – `legal-content.ts`. */
@Component({
  selector: 'app-legal',
  templateUrl: './legal.page.html',
  styles: `
    section {
      padding: 0 16px;
    }
    h2 {
      font-size: 1.1rem;
      margin: 20px 0 8px;
    }
    p {
      line-height: 1.5;
      margin: 0 0 10px;
      color: var(--ion-color-step-750, var(--ion-text-color));
    }
    .copyright {
      text-align: center;
      padding: 16px;
    }
  `,
  imports: [
    BrandComponent,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonLabel,
    IonNote,
  ],
})
export class LegalPage {
  protected readonly legal = LEGAL;
  protected readonly sections = LEGAL_SECTIONS;
  protected readonly licenses = LICENSES;
  protected readonly copyright = copyrightLine();
}
