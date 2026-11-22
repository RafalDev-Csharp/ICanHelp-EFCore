/**
 * Treść okna „Jak to działa?” – jedno miejsce do zmiany tekstów, kont testowych i filmów (bez szukania po szablonach).
 */

/** Konto testowe z danymi demo (`DemoDataSeeder` – baza deweloperska i pokazowa na Azure, hasło wspólne). */
export interface DemoAccount {
  name: string;
  email: string;
  password: string;
  /** Kim jest w danych demo – podpowiedź, co sprawdzić. */
  role: string;
  hint: string;
}

export const DEMO_ACCOUNTS: readonly DemoAccount[] = [
  {
    name: 'Anna Kowalska',
    email: 'anna@test.pl',
    password: 'Test1234!',
    role: 'Zleceniodawczyni z Łodzi',
    hint: 'Ma ogłoszenia (kran, trawnik, szafa) i oferty od pomocników – przyjmij którąś w „Zleceniach”.',
  },
  {
    name: 'Marek Nowak',
    email: 'marek@test.pl',
    password: 'Test1234!',
    role: 'Pomocnik – hydraulik, złota rączka',
    hint: 'Składa oferty i negocjuje – zobacz „Zlecenia → Pomagam”, zapytaj o ogłoszenie albo złóż ofertę.',
  },
];

/** Film na YouTube (instrukcja, reklama). Pusta lista = sekcja „Filmy” ukryta. */
export interface HelpVideo {
  title: string;
  url: string;
  /** Np. „1 min”, „pion – telefon”. */
  note?: string;
}

export const HELP_VIDEOS: readonly HelpVideo[] = [
  { title: 'Instrukcja – jak korzystać z aplikacji', url: 'https://www.youtube.com/watch?v=ZwuA-cNdNNg' },
];

/** Krok „jak to działa” – ikona Ionicons (zarejestrowana w oknie pomocy), tytuł, opis. */
export interface HelpStep {
  icon: string;
  title: string;
  text: string;
}

export const HELP_STEPS: readonly HelpStep[] = [
  {
    icon: 'search-outline',
    title: 'Szukaj',
    text: 'Przeglądaj ogłoszenia sąsiadów na liście albo na mapie. Filtruj po kategorii, odległości i cenie.',
  },
  {
    icon: 'add-circle-outline',
    title: 'Dodaj ogłoszenie',
    text: 'Potrzebujesz pomocy? Opisz problem, dodaj zdjęcia, budżet i miejsce. Sąsiedzi zadadzą pytania i złożą oferty.',
  },
  {
    icon: 'chatbubbles-outline',
    title: 'Negocjuj',
    text: 'Pomocnik składa ofertę z ceną i terminem. Możesz ją przyjąć, odrzucić albo zaproponować inne warunki (kontroferta).',
  },
  {
    icon: 'briefcase-outline',
    title: 'Zlecenia',
    text: '„Zlecam” – Twoje ogłoszenia, „Pomagam” – zlecenia, w których pomagasz. Po przyjęciu oferty widać kontakt do drugiej strony.',
  },
  {
    icon: 'checkmark-done-outline',
    title: 'Realizacja',
    text: 'Pomocnik rozpoczyna pracę i zgłasza wykonanie, zleceniodawca potwierdza. Gdy coś pójdzie nie tak – można zrezygnować albo przerwać z podaniem powodu.',
  },
  {
    icon: 'star-outline',
    title: 'Oceny',
    text: 'Po zakończeniu obie strony wystawiają sobie oceny – widać je w publicznym profilu.',
  },
  {
    icon: 'notifications-outline',
    title: 'Alerty i powiadomienia',
    text: 'W Konto → Alerty ustaw obszar albo trasę – damy znać o nowych ogłoszeniach w okolicy lub po drodze.',
  },
];

/** Najczęstsze problemy: pytanie → odpowiedź. */
export interface HelpFaq {
  question: string;
  answer: string;
}

export const HELP_FAQ: readonly HelpFaq[] = [
  {
    question: 'Nie mogę dodać ogłoszenia ani złożyć oferty',
    answer: 'Te akcje wymagają konta. Zaloguj się albo użyj konta testowego powyżej.',
  },
  {
    question: 'Nie widzę ogłoszeń w pobliżu',
    answer:
      'Sprawdź filtry w „Szukaj” (kategoria, odległość). Dane testowe są w Łodzi, Warszawie, Skierniewicach i Łowiczu – przełącz na mapę całej Polski.',
  },
  {
    question: 'Nie dostaję powiadomień na telefon',
    answer:
      'Zainstaluj aplikację (w przeglądarce: „Dodaj do ekranu głównego”) i zezwól na powiadomienia, gdy aplikacja zapyta.',
  },
  {
    question: 'Nie mogę przyjąć oferty',
    answer:
      'Jeśli ogłoszenie zmieniono po złożeniu oferty, pomocnik musi ją podtrzymać albo zaktualizować – dostanie o tym powiadomienie.',
  },
  {
    question: 'Pierwsze wejście trwa długo',
    answer: 'Wersja pokazowa działa na darmowym serwerze, który usypia – pierwsze otwarcie może trwać do 1–2 minut.',
  },
];
