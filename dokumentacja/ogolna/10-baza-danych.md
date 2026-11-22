# 10. Baza danych

Wszystkie trwałe dane leżą w **SQL Server**. Kod nie pisze zapytań SQL ręcznie (poza kilkoma wyjątkami) – robi to
za niego **Entity Framework Core** (EF), biblioteka, która tłumaczy obiekty C# na tabele i zapytania.

## Entity Framework w trzech zdaniach

1. Klasa `ICanHelpDbContext` (w Infrastructure) opisuje, jakie encje są w bazie (`Users`, `Announcements`, …).
2. **Konfiguracje** (`DAL/Configurations`) mówią, jak encja leży w tabeli: które kolumny, jakie klucze, indeksy,
   jak zapisać obiekt wartości (np. `Price` jako dwie kolumny: kwota i waluta).
3. Gdy kod zmienia obiekt i woła `SaveChanges`, EF sam wylicza, jakie `INSERT` / `UPDATE` / `DELETE` wysłać.

Dzięki temu domena (Core) w ogóle nie wie o bazie: encje to zwykłe klasy, a cała wiedza „jak to zapisać” jest
w Infrastructure.

## Główne tabele

| Obszar | Tabele |
|---|---|
| Konta | `Users`, `RefreshTokens`, `UserDevices`, `LikedUsers` |
| Ogłoszenia | `Announcements`, `Offers`, `Images`, `AnnouncementChanges` (+ `AnnouncementFieldChanges`), `JobExits`, `LikedAnnouncements` |
| Kategorie | `Categories`, `Subcategories` |
| Rozmowy | `Conversations`, `ConversationMessages` |
| Oceny | `Ratings` |
| Powiadomienia | `Notifications`, `OutboxMessages` |
| Alerty | `AnnouncementAlerts` |

Kilka zasad, które widać w strukturze:

- **Części agregatu** (oferty, zdjęcia, zmiany przy ogłoszeniu) mają klucz obcy do korzenia i znikają razem z nim
  (`Cascade`). Wszystkie inne powiązania są „twarde” (`Restrict`) – nie da się przypadkiem usunąć użytkownika,
  który ma ogłoszenia.
- **Między agregatami są tylko identyfikatory** (np. ogłoszenie ma `OwnerId`), bez „nawigacji” w kodzie. Ogłoszenie
  nie ładuje całego obiektu użytkownika – nie potrzebuje go do swoich reguł.
- **Enumy zapisywane jako tekst** (`"Open"`, `"Accepted"`), nie jako liczby – w bazie od razu widać, co to znaczy,
  i zmiana kolejności w kodzie niczego nie psuje.
- **Token współbieżności.** Ogłoszenie ma pole `Revision`; jeśli dwie osoby zmienią je w tym samym czasie, druga
  zmiana dostanie błąd 409 zamiast nadpisać pierwszą.

## Migracje – historia zmian struktury bazy

Struktura bazy zmieniała się razem z aplikacją. Każda zmiana to **migracja** – plik w `DAL/Migrations` z instrukcją
„jak przejść z poprzedniej wersji do nowej” (np. `Conversations` dodała tabele rozmów, `JobExits` – rezygnacje
i przerwania). Przy starcie API `DbInitializer` sprawdza, które migracje jeszcze nie były wykonane, i wykonuje je.
Potem dodaje kategorie (Hydraulika, Elektryka, Ogród i podwórko, Sprzątanie…), jeśli ich nie ma.

> **Dlaczego migracje przy starcie?** Nie trzeba pamiętać o ręcznym aktualizowaniu bazy po wdrożeniu – nowa wersja
> aplikacji sama doprowadza bazę do właściwego stanu. W chmurze `DbInitializer` dodatkowo czeka do 3 minut,
> aż „uśpiona” darmowa baza się obudzi.

## Wyszukiwanie po odległości

„Blisko mnie” i alerty wymagają liczenia odległości na kuli ziemskiej. Robi to sam SQL Server:

- ogłoszenie ma kolumnę `GeoPoint` typu **`geography`** (punkt na Ziemi), wyliczaną automatycznie z szerokości
  i długości geograficznej,
- na tej kolumnie jest **indeks przestrzenny** – baza nie musi liczyć odległości do każdego ogłoszenia, tylko szybko
  zawęża kandydatów,
- zapytanie „w promieniu 10 km, od najbliższych” to w kodzie `IsWithinDistance(...)` i `Distance(...)`, które EF
  tłumaczy na funkcje SQL Servera.

Alerty działają podobnie, tylko odwrotnie: alert ma swoją **strefę** (`Zone`) – koło wokół punktu albo pas wokół
trasy – policzoną przez SQL Server przy zapisie alertu. Nowe ogłoszenie sprawdza się pytaniem „w które strefy
wpada ten punkt?”.

> **Dlaczego liczy baza, a nie C#?** Baza z indeksem przestrzennym przegląda tylko pobliskie wiersze. Program
> musiałby wczytać *wszystkie* ogłoszenia i dla każdego liczyć odległość – przy tysiącach ogłoszeń to wyraźnie wolniej.

## Gdzie działa baza

| Środowisko | Baza |
|---|---|
| programowanie | SQL Server 2022 w Dockerze (`docker compose up -d`, port 1433) |
| testy integracyjne | osobny SQL Server uruchamiany automatycznie na czas testów (Testcontainers) |
| Azure | Azure SQL Database |

Adres bazy (connection string) jest w `appsettings.json` dla programowania, a na serwerze nadpisuje go zmienna
środowiskowa `ConnectionStrings__DefaultConnection`.

## Dane pokazowe

Gdy baza jest pusta, a włączone jest `Seed:DemoData` (w Development i na pokazowym Azure), `DemoDataSeeder`
dodaje użytkowników (Anna, Marek i inni), ogłoszenia w Łodzi i Warszawie ze zdjęciami, oferty i rozmowy – żeby od
razu było co oglądać.
