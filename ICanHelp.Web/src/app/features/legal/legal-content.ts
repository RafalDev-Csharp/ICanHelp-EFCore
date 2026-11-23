/**
 * Treść ekranu „Informacje prawne” (`/about`): prawa autorskie, zasady korzystania, prywatność i licencje.
 * Właściciela i kontakt ustaw tutaj – pusty `contactEmail` = sekcji kontaktu nie pokazujemy.
 */
export const LEGAL = {
  appName: 'ICanHelp',
  /** Właściciel praw autorskich (imię i nazwisko albo nazwa firmy). */
  owner: 'Rafał Błaszczyk',
  firstYear: 2026,
  /** Adres do spraw prawnych i RODO (pusty = nie pokazujemy). */
  contactEmail: 'rafalblaszczykdev@gmail.com',
  updatedAt: '22.11.2026',
} as const;

/** „© 2026 ICanHelp” albo „© 2026–2027 ICanHelp”. */
export function copyrightLine(now: Date = new Date()): string {
  const year = now.getFullYear();
  const years = year > LEGAL.firstYear ? `${LEGAL.firstYear}–${year}` : `${LEGAL.firstYear}`;
  return `© ${years} ${LEGAL.appName}`;
}

export interface LegalSection {
  id: string;
  title: string;
  paragraphs: readonly string[];
}

export const LEGAL_SECTIONS: readonly LegalSection[] = [
  {
    id: 'copyright',
    title: 'Prawa autorskie',
    paragraphs: [
      'Aplikacja ICanHelp – kod, wygląd, logo, nazwa i teksty – jest chroniona prawem autorskim (ustawa o prawie ' +
        'autorskim i prawach pokrewnych). Wszelkie prawa zastrzeżone. Kopiowanie, rozpowszechnianie lub ' +
        'wykorzystywanie ich w całości albo w części bez zgody właściciela jest zabronione.',
      'Treści dodane przez użytkowników (ogłoszenia, zdjęcia, wiadomości, oceny) należą do ich autorów. Dodając je, ' +
        'udzielasz ICanHelp niewyłącznej, nieodpłatnej zgody na ich wyświetlanie w aplikacji, w zakresie potrzebnym ' +
        'do jej działania. Dodawaj tylko treści i zdjęcia, do których masz prawa.',
    ],
  },
  {
    id: 'terms',
    title: 'Zasady korzystania',
    paragraphs: [
      'ICanHelp jest w fazie testów (wersja próbna). Funkcje i dane mogą się zmieniać, a konta i ogłoszenia testowe ' +
        'mogą zostać usunięte.',
      'Aplikacja tylko łączy osoby szukające pomocy z osobami, które chcą pomóc. Umowa o wykonanie zlecenia (zakres, ' +
        'cena, płatność, jakość) zawierana jest bezpośrednio między użytkownikami – ICanHelp nie jest jej stroną, nie ' +
        'pośredniczy w płatnościach i nie odpowiada za jej wykonanie.',
      'Zabronione są treści niezgodne z prawem, obraźliwe, wprowadzające w błąd, spam oraz podawanie się za inną ' +
        'osobę. Takie treści i konta możemy usunąć lub zablokować.',
      'Zakładając konto, akceptujesz te zasady i politykę prywatności poniżej – zapisujemy datę tej zgody.',
    ],
  },
  {
    id: 'privacy',
    title: 'Prywatność (RODO)',
    paragraphs: [
      `Administratorem danych osobowych jest ${LEGAL.owner} – kontakt: ${LEGAL.contactEmail}.`,
      'Przetwarzamy dane podane przy rejestracji i w ogłoszeniach: imię i nazwisko, nazwę użytkownika, e-mail, ' +
        'telefon, miejscowość, przybliżone położenie ogłoszeń, wiadomości, oferty i oceny – wyłącznie po to, żeby ' +
        'aplikacja działała (art. 6 ust. 1 lit. b RODO).',
      'Dane kontaktowe (telefon, e-mail) widzi druga strona dopiero po przyjęciu oferty. Twoja dokładna pozycja nie ' +
        'jest pokazywana innym – używamy jej tylko po kliknięciu „Blisko mnie” lub „Moja pozycja”.',
      'Gdy sam włączysz „Jestem w okolicy” (za każdym razem potwierdzasz zgodę), zapisujemy tylko Twoją ostatnią ' +
        'pozycję i czas jej wygaśnięcia (najwyżej 8 h) – bez historii, bez śledzenia w tle. Po wygaśnięciu lub ' +
        'wyłączeniu pozycja jest usuwana. Inni widzą najwyżej liczbę pomocników w pobliżu, nigdy Twoje położenie.',
      'Aplikacja zapisuje w przeglądarce (localStorage) tylko to, co potrzebne do działania: sesję logowania, motyw ' +
        'i ustawienia powiadomień. Nie używamy plików cookie reklamowych ani analitycznych.',
      'Masz prawo dostępu do swoich danych, ich poprawienia, usunięcia, ograniczenia przetwarzania, przeniesienia ' +
        'oraz skargi do Prezesa UODO.',
      'Konto usuniesz sam w zakładce Konto → „Usuń konto” (potwierdzenie hasłem). Od razu usuwamy wtedy Twoje dane ' +
        'osobowe (imię i nazwisko, nazwę użytkownika, e-mail, telefon, adres, opis), sesje logowania, urządzenia do ' +
        'powiadomień, alerty, powiadomienia i polubienia; Twoje otwarte ogłoszenia anulujemy, a oczekujące oferty ' +
        'wycofujemy. Zakończone zlecenia, oferty, wiadomości i oceny, które są też częścią historii innych osób, ' +
        'zostają – podpisane „Konto usunięte”. Konta nie da się usunąć w trakcie przyjętego zlecenia: najpierw z niego ' +
        'zrezygnuj albo je przerwij.',
    ],
  },
];

export interface LicenseEntry {
  name: string;
  license: string;
  url: string;
}

/** Biblioteki i usługi, z których korzysta aplikacja – z licencją lub wymaganą atrybucją. */
export const LICENSES: readonly LicenseEntry[] = [
  { name: 'Dane mapy © autorzy OpenStreetMap', license: 'ODbL', url: 'https://www.openstreetmap.org/copyright' },
  { name: 'Wyszukiwanie adresów – Nominatim', license: 'dane OSM, ODbL', url: 'https://nominatim.org' },
  { name: 'Podpowiedzi adresów – Photon (komoot)', license: 'dane OSM, ODbL', url: 'https://photon.komoot.io' },
  { name: 'Trasy – openrouteservice (HeiGIT)', license: 'dane OSM, ODbL', url: 'https://openrouteservice.org' },
  { name: 'Leaflet', license: 'BSD-2-Clause', url: 'https://leafletjs.com' },
  { name: 'Angular', license: 'MIT', url: 'https://angular.dev' },
  { name: 'Ionic Framework, Ionicons', license: 'MIT', url: 'https://ionicframework.com' },
  { name: 'Firebase Cloud Messaging (powiadomienia push)', license: 'Google', url: 'https://firebase.google.com' },
  { name: '.NET, ASP.NET Core, Entity Framework Core', license: 'MIT', url: 'https://dotnet.microsoft.com' },
];
