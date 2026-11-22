# 9. Frontend – aplikacja w przeglądarce i na telefonie

Frontend (`ICanHelp.Web`) to wszystko, co widzi użytkownik. Ten rozdział wyjaśnia, z czego jest zbudowany,
jak jest poukładany i jak z niego wychodzą żądania do API.

## Technologie w jednym zdaniu każda

| Technologia | Po co |
|---|---|
| **Angular** | framework aplikacji: komponenty (kawałki ekranu), routing (adresy → ekrany), wstrzykiwanie zależności, HTTP |
| **Ionic** | gotowe komponenty wyglądające jak aplikacja mobilna: dolne zakładki, listy, okna, przyciski, gesty |
| **TypeScript** (tryb ścisły) | JavaScript z typami – błędy wychodzą przy budowaniu, nie u użytkownika |
| **Sygnały** (`signal`, `computed`) | stan aplikacji, który sam odświeża ekran, gdy się zmieni |
| **Leaflet** + OpenStreetMap | mapa z pinezkami, promieniem i trasą |
| **SignalR** (klient) | stałe połączenie z serwerem – powiadomienia na żywo |
| **Firebase** (klient) | odbieranie pushy |
| **NSwag** | generuje klienta API w TypeScripcie z opisu Swagger backendu |
| **Vitest**, **Playwright** | testy jednostkowe i testy „przeklikania” aplikacji w przeglądarce |

## Ekrany i nawigacja

Na dole ekranu jest **pasek pięciu zakładek**, a w nagłówku **dzwonek** powiadomień:

| Zakładka | Adres | Co tam jest |
|---|---|---|
| **Szukaj** | `/announcements` | fraza, kategorie, lista ↔ mapa, „Blisko mnie”; dalej szczegóły ogłoszenia i jego edycja |
| **Ulubione** | `/liked` | polubione ogłoszenia |
| **Dodaj** | `/add` | formularz nowego ogłoszenia (pola, miejsce na mapie, zdjęcia) |
| **Zlecenia** | `/conversations` | **Zlecam** (moje ogłoszenia) i **Pomagam** (moje wątki jako pomocnik), pogrupowane wg statusu; dalej wątek rozmowy |
| **Konto** | `/profile` | dane, oceny, alerty, motyw, instalacja aplikacji, pomoc, informacje prawne |

Osobno: `/login`, `/register` (poza zakładkami) i `/notifications` (z dzwonka).

Zakładki są dostępne **bez logowania** – w miejscach, które wymagają konta, pojawia się przycisk „Zaloguj się”.
Głębsze ekrany wymagające konta (wątek, edycja, alerty…) chroni **`authGuard`**: niezalogowanego przenosi na
`/login?returnUrl=…`, a po zalogowaniu wraca tam, gdzie był. Szczegóły ogłoszenia i profil użytkownika są publiczne.

Ekrany ładują się **leniwie** (`loadComponent`) – kod ekranu pobiera się dopiero, gdy ktoś na niego wejdzie,
więc start aplikacji jest szybki.

## Jak jest poukładany kod

```text
src/app/
├── core/        jedna instancja na całą aplikację
│   ├── api/            wygenerowany klient API (NSwag) + ApiCommands
│   ├── auth/           AuthService (kto jest zalogowany, tokeny), authGuard
│   ├── interceptors/   authInterceptor (token), errorInterceptor (błędy → komunikat)
│   ├── notifications/  NotificationsService (SignalR, licznik, toast), teksty powiadomień
│   ├── pwa/            PushService (zgoda, rejestracja urządzenia), instalacja aplikacji
│   ├── geo/            pozycja GPS, wyszukiwanie adresów, trasy
│   ├── theme/, ui/     motyw jasny/ciemny; komunikaty, okna dialogowe
├── shared/      klocki wielokrotnego użytku: mapa, „wczytuję” / „nie udało się”,
│                listy z API, pipe'y (cena, „2 h temu”)
├── features/    ekrany według obszaru: announcements, offers, conversations, orders,
│                notifications, profile, ratings, alerts, auth, help, legal
└── tabs/        pasek zakładek i trasy
```

**Zasada:** `features` korzystają z `shared` i `core`, a nie odwrotnie. Obszar (np. `offers`) ma swoje serwisy
z akcjami (`OffersService`, `JobService`) i czyste funkcje z regułami (np. które przyciski pokazać przy ofercie).

## Jak wychodzi żądanie z frontendu

![Od kliknięcia na ekranie do żądania HTTP](diagramy/08-frontend.svg)

1. **Komponent ekranu** reaguje na kliknięcie i woła **serwis obszaru**, np. `OffersService.make(...)`.
2. Serwis prowadzi użytkownika przez akcję: okno z formularzem, pytanie „na pewno?”, i wywołuje **klienta API**:
   `client.postOffer(...)` – metodę wygenerowaną przez NSwag.
3. Żądanie przechodzi przez **interceptory**: `authInterceptor` dokleja token (i odświeża go w razie potrzeby),
   `errorInterceptor` zamienia ewentualny błąd na komunikat po polsku.
4. Po sukcesie `ApiCommands` pokazuje krótki komunikat („Oferta wysłana.”), a serwis zwraca wynik ekranowi,
   który przeładowuje dane.

Do odczytu ekrany używają wspólnych klocków: `RemoteItem` (jeden zasób) i `RemoteList` / `PagedList` (lista,
z doładowywaniem kolejnych stron). Każdy z nich ma stan `loading | ready | failed`, więc każdy ekran tak samo
pokazuje „wczytuję” i „nie udało się – spróbuj ponownie”.

> **Dlaczego klient API jest generowany?** Ręczne pisanie żądań to miejsce na literówki w adresach i niezgodności
> typów („czy to pole to `price` czy `amount`?”). Wygenerowany klient ma dokładnie te same nazwy i typy co backend.
> Zmiana w API → `npm run api` → kompilator pokazuje, co trzeba poprawić na froncie.
>
> **Dlaczego sygnały, a nie NgRx (rozbudowana biblioteka stanu)?** Stan tej aplikacji jest prosty: kto jest
> zalogowany, ile jest nieprzeczytanych powiadomień, co jest na ekranie. Sygnały w serwisach wystarczą i są
> wbudowane w Angulara – mniej kodu, mniej pojęć do nauczenia.

## PWA – aplikacja do zainstalowania

Frontend jest **PWA** (Progressive Web App). W praktyce znaczy to:

- **manifest** (`manifest.webmanifest`) – nazwa, ikony, kolory; dzięki niemu przeglądarka proponuje „Zainstaluj”
  i aplikacja dostaje ikonę na ekranie telefonu, otwiera się bez paska adresu,
- **service worker** (`app-sw.js`) – kawałek kodu działający w tle przeglądarki: trzyma pliki aplikacji w pamięci
  (szybki start, działa przy słabym zasięgu) i **odbiera pushe**, gdy aplikacja jest zamknięta,
- **push** – o zgodę aplikacja pyta *w dobrym momencie* (np. po wysłaniu oferty: „Powiadomić Cię, gdy zleceniodawca
  odpowie?”), a nie od razu po wejściu. Po zgodzie rejestruje urządzenie w API (`POST api/me/devices`).

> **Dlaczego PWA, a nie od razu aplikacje w Google Play i App Store?** Jeden kod działa wszędzie: na komputerze,
> na Androidzie i na iPhonie. Nie ma opłat i weryfikacji w sklepach, a poprawka trafia do wszystkich od razu po
> wdrożeniu. Na etap testów z ludźmi to najszybsza droga. Aplikacje sklepowe (Capacitor) są zaplanowane na później
> i użyją tego samego kodu.

## Konfiguracja

Ustawienia frontu są w `src/environments/environment*.ts`:

- `apiUrl` – pusty = API pod tym samym adresem co aplikacja (tak jest i lokalnie, i na Azure),
- `firebase` + `vapidKey` – publiczna konfiguracja pushy (puste = push wyłączony),
- `openRouteServiceKey` – klucz do wyznaczania tras alertów (pusty = linia prosta zamiast drogi).

Podczas programowania (`npm start`, port 4200) plik `proxy.conf.json` przekierowuje `/api` i `/hubs` do backendu
na porcie 5080, więc front „myśli”, że API jest pod tym samym adresem.
