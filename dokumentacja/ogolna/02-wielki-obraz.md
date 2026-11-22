# 2. Wielki obraz

Zanim zajrzymy do kodu, popatrzmy na system z daleka: jakie są jego części, gdzie działają i jak ze sobą rozmawiają.

![Części systemu ICanHelp i połączenia między nimi](diagramy/01-system.svg)

## Trzy główne części

### 1. Aplikacja użytkownika – frontend (`ICanHelp.Web`)

To, co człowiek widzi: ekrany, przyciski, mapa, czat. Napisana w **Angularze** z biblioteką komponentów **Ionic**
(dzięki niej wygląda i zachowuje się jak aplikacja na telefon). Działa **w przeglądarce** – na komputerze i na
telefonie – i można ją **zainstalować** na ekranie głównym telefonu jak zwykłą aplikację. Taki rodzaj aplikacji
nazywa się **PWA** (Progressive Web App).

Frontend sam niczego nie zapisuje na stałe. Wszystko, co ma przetrwać (ogłoszenia, oferty, wiadomości), wysyła do
backendu i od niego pobiera.

### 2. Serwer – backend (`ICanHelp.Api` + trzy biblioteki)

Program w **.NET 9 (C#)**, który:

- przyjmuje **żądania HTTP** od frontendu pod adresami `/api/...` (np. „pokaż ogłoszenia w promieniu 10 km”,
  „złóż ofertę”) i odpowiada danymi w formacie **JSON**,
- **pilnuje reguł** (np. „nie można złożyć oferty na własne ogłoszenie”, „ocenić można tylko po zakończeniu”),
- **zapisuje i czyta dane** z bazy,
- **wysyła powiadomienia** – na żywo przez **SignalR** (stałe połączenie z otwartą aplikacją, adres
  `/hubs/notifications`) i jako **push** na telefon,
- **serwuje sam frontend** – zbudowane pliki aplikacji leżą w folderze `wwwroot` serwera, więc aplikacja i API są
  pod jednym adresem.

Backend jest podzielony na cztery projekty (warstwy) – o tym cały [rozdział 3](03-warstwy-backendu.md).

### 3. Baza danych – SQL Server

Tu leży wszystko, co trwałe: użytkownicy, ogłoszenia, oferty, wiadomości, oceny, powiadomienia, alerty.
Lokalnie SQL Server działa w **Dockerze** (`docker compose up -d`), w chmurze to **Azure SQL Database**.
SQL Server umie też liczyć odległości na kuli ziemskiej (typ `geography`) – dzięki temu działa „Blisko mnie”
i alerty „na trasie”.

Zdjęcia z ogłoszeń nie trafiają do bazy, tylko jako **pliki na dysk serwera** (w bazie jest tylko ścieżka do pliku).

## Praca w tle

Nie wszystko dzieje się w odpowiedzi na kliknięcie. W tym samym procesie co API działają **usługi w tle**:

| Usługa | Kiedy działa | Co robi |
|---|---|---|
| `DbInitializer` | raz, przy starcie | tworzy / aktualizuje strukturę bazy (migracje), dodaje kategorie |
| `DemoDataSeeder` | raz, przy starcie, tylko gdy włączony | wypełnia pustą bazę danymi pokazowymi (Anna, Marek…) |
| `OutboxBackgroundService` | co 2 sekundy | zamienia zapisane zdarzenia (np. „złożono ofertę”) na powiadomienia i je wysyła |

Ta ostatnia jest na tyle ważna, że ma własny [rozdział 7](07-zdarzenia-i-powiadomienia.md).

## Usługi zewnętrzne

Część pracy robią darmowe usługi z zewnątrz. Większość z nich woła **bezpośrednio frontend** (przeglądarka
użytkownika), a nie serwer:

| Usługa | Do czego | Kto woła |
|---|---|---|
| **OpenStreetMap** (kafelki mapy) + biblioteka **Leaflet** | rysowanie mapy | frontend |
| **Photon** | podpowiedzi adresu w trakcie pisania | frontend |
| **Nominatim** | zamiana adresu na współrzędne | frontend |
| **OpenRouteService** | wyznaczenie trasy dla alertu „po drodze” | frontend |
| **Firebase Cloud Messaging (FCM)** | dostarczanie pushy na telefon / do przeglądarki | frontend (rejestruje urządzenie), backend (wysyła) |

> **Dlaczego tak?** Mapy i adresy to dane publiczne – nie ma powodu przepuszczać ich przez nasz serwer. Gdy
> przeglądarka woła te usługi sama, serwer ma mniej pracy, a użytkownik szybciej dostaje odpowiedź. Push to wyjątek:
> wysłać go może tylko ktoś, kto zna tajny klucz konta Firebase, a taki klucz może leżeć wyłącznie na serwerze.

## Gdzie to wszystko działa

| Środowisko | Frontend | API | Baza |
|---|---|---|---|
| **Programowanie (na co dzień)** | `npm start` → http://localhost:4200 (przekierowuje `/api` i `/hubs` do API) | `dotnet run` → http://localhost:5080 | SQL Server w Dockerze |
| **Test „jak na produkcji” lokalnie** | zbudowany i serwowany przez API | https://localhost:7080 (`serve-local.cmd`) | SQL Server w Dockerze |
| **Chmura (pokaz / MVP)** | serwowany przez API | Azure App Service – https://icanhelp-u.azurewebsites.net | Azure SQL Database |

> **Dlaczego jeden adres dla frontendu i API?** Gdy aplikacja i API są pod tą samą domeną, przeglądarka nie robi
> dodatkowych zapytań „czy wolno?” (CORS), service worker (instalacja, push) działa bez dodatkowej konfiguracji,
> a do wdrożenia jest jedna rzecz zamiast dwóch. Dla aplikacji tej wielkości to najprostsze i najtańsze rozwiązanie.

## Folder po folderze

```text
ICanHelpApp/
├── ICanHelp.Core               ← serce: pojęcia i reguły biznesowe (czysty C#)
├── ICanHelp.Application        ← przypadki użycia: „złóż ofertę”, „przyjmij ofertę”…
├── ICanHelp.Infrastructure     ← technika: baza danych, tokeny, push, pliki, praca w tle
├── ICanHelp.Api                ← wejście z sieci: kontrolery HTTP, SignalR, pliki frontendu
├── ICanHelp.Web                ← frontend (Angular + Ionic, PWA)
├── ICanHelp.*.Tests            ← testy backendu (trzy projekty)
├── docs/                       ← notatki robocze z budowy (plany kroków, historia)
├── dokumentacja/               ← ta dokumentacja
├── scripts/                    ← skrypty: weryfikacja, wdrożenie na Azure
├── marketing/                  ← spot reklamowy i montaż filmów
├── docker-compose.yml          ← lokalny SQL Server
└── verify.cmd, serve-local.cmd, start-all.cmd   ← najczęstsze polecenia (rozdziały 11–12)
```
