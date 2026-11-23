# ICanHelpApp – kontekst projektu dla asystenta AI

> Ten plik czyta agent AI na początku każdej sesji. Trzymaj go krótkim (< 150 linii): szczegóły obszarów → `docs/ARCHITEKTURA.md`,
> pełny opis kroku → `docs/HISTORIA-KROKOW.md`. Po kroku zaktualizuj tylko „Stan prac” (jedna linia).

## Pomysł
Marketplace drobnej pomocy sąsiedzkiej. **Zleceniodawca (Client)** publikuje ogłoszenie z problemem (cieknący kran, malowanie,
porada). **Pomocnik (Helper)**, który zna się na rzeczy i najlepiej przejeżdża w pobliżu, składa ofertę z ceną. Strony negocjują
(kontroferty), zleceniodawca akceptuje → zlecenie → wykonane → wzajemne oceny. Rola to rola w transakcji, nie rola konta.

## Stack
- .NET 9, C# (Nullable), EF Core 9 + SQL Server. Clean Architecture: `Core` (domena) ← `Application` (CQRS, DTO) ←
  `Infrastructure` (EF, repozytoria) ← `Api` (ASP.NET Core). Frontend: `ICanHelp.Web` (Angular + Ionic PWA, własny `CLAUDE.md`).
- Testy: xUnit + Shouldly – `Core.Tests`, `Application.Tests` (ręczne fake'i w `Fakes/`), `Api.Tests` (integracyjne:
  `WebApplicationFactory` + SQL Server z Testcontainers, `[Trait("Category","Integration")]`). Nie FluentAssertions 8+ (licencja płatna).

## Zasady w kodzie (stosuj zawsze)
1. **Core nie zależy od niczego** (żadnego EF, ASP.NET). Tylko czysty C#.
2. Encje: `private set`, prywatny bezparametrowy konstruktor dla EF, publiczny konstruktor przyjmujący **tylko wartości**.
   Części agregatu (`Offer`, `Image`, `Subcategory`) mają konstruktor `internal` – tworzy je korzeń (`announcement.AddOffer(...)`).
3. Kolekcje: `private readonly List<T> _items = new(); public IReadOnlyCollection<T> Items => _items.AsReadOnly();`
4. Logika biznesowa w encjach (np. `announcement.AcceptOffer(offerId)`), nie w handlerach.
5. VO jako `sealed record` z walidacją w konstruktorze. Wyjątki public, dziedziczą po `CustomExceptions`; łamanie reguły biznesowej →
   `DomainRuleException` (409), złe dane → własny `Invalid*Exception` (400), brak zasobu → klasa po `NotFoundException` (404),
   „już istnieje” → po `AlreadyExistsException` (409). Identyfikatory: VO `Id` i `UserId`.
6. Daty `DateTime` UTC. Domena **nie woła** `DateTime.UtcNow` – czas dostaje parametrem; w Application czas daje `IClock`.
7. Status zamiast wielu booli (`AnnouncementStatus`, `OfferStatus`).
8. EF: każdą relację konfiguruj **raz** (wewnątrz agregatu – w konfiguracji korzenia). Konwertery VO i enumy (jako string) globalnie
   w `ConfigureConventions`. VO z kilkoma polami → `ComplexProperty`/`OwnsOne`. Między agregatami tylko FK, bez nawigacji.
9. SQL Server: domyślnie `DeleteBehavior.Restrict`, `Cascade` tylko dla części agregatu.
10. Async wszędzie (`CancellationToken`), repozytorium per agregat (interfejs w Core). Repozytoria **nie** wołają `SaveChanges` –
    robi to `IUnitOfWork.ExecuteAsync(...)` (`SqlUnitOfWork` = transakcja + SaveChanges + przeniesienie zdarzeń do outboksa).
11. Nazwy w kodzie po angielsku, komentarze mogą być po polsku.
12. Klasy z zależnościami z DI (handlery, repozytoria, serwisy): konstruktor główny `class X(IDep dep) : IFoo` – bez pól `_dep`
    i przypisań. Powtarzalne kroki do wspólnych miejsc (niżej), nie kopiuj ich do kolejnego handlera / kontrolera.

## Model domeny (Core) – szczegóły metod i reguł: `docs/ARCHITEKTURA.md` „Model domeny”
- `User` (+ `ContactData`), `RefreshToken` (hash, rotacja), `UserDevice` (token FCM, max 10) – `Entities/Users`
- `Announcement` (agregat): Offers, Images (max 5), Revision (token współbieżności, +1 przy realnej edycji), Changes; `AggregateRoot`
  z `DomainEvents`. Klasa `partial` w 4 plikach: `Announcement.cs` (treść, rewizje), `.Images.cs`, `.Negotiation.cs` (oferty –
  warunki w VO `OfferTerms`), `.Job.cs` (realizacja, wyjścia, ocena). `Category` → `Subcategory`. `Rating` (raz na ogłoszenie
  i oceniającego). `LikedAnnouncement`, `LikedUser`.
- `Conversation` (`Entities/Negotiations`): jeden wątek na (ogłoszenie, pomocnik), wiadomości, znaczniki przeczytania.
- `Notification` (`Entities/Notifications`): powstaje w tle z outboksa. `AnnouncementAlert` (`Entities/Alerts`): obszar / trasa.

## Przepływ statusów
Announcement: `Open` → (AcceptOffer) `Accepted` → (Start) `InProgress` → (Complete) `Completed`; `Open`/`Accepted` → `Cancelled`;
F11 E: `Accepted` → (Abandon, każda strona, z powodem) `Open`; `InProgress` → (Interrupt) `Interrupted` (końcowy, bez ocen;
F11 G: druga strona dopisuje raz stanowisko – `RespondToJobExit`).
Offer: `Pending` → `Accepted` | `Rejected` | `Withdrawn` | `Countered` (zastąpiona kontrofertą) | `Revised` (autor zaktualizował nieaktualną);
`Accepted` → `Abandoned` (zlecenie zerwane przed startem – ten pomocnik nie złoży już oferty, jego wątek tylko do odczytu).
Akceptuje/odrzuca/kontruje **druga strona** niż autor oferty; wycofuje tylko autor. Oferty tylko w `Open`; po akceptacji pozostałe
`Pending` → `Rejected`. Oferta sprzed ostatniej edycji jest nieaktualna (`IsOutdated`) – nie da się jej przyjąć; druga strona może kontrować,
autor – zmienić każdą swoją oczekującą (`ReviseOffer`, `POST …/offers/{id}/revise`).
`Start` – tylko zaakceptowany pomocnik; `ReportDone` (InProgress, raz, `DoneReportedAt`) – pomocnik; `Complete` (z Accepted lub
InProgress) i `Cancel` – właściciel; Start / ReportDone / Complete / Abandon / Interrupt → powiadomienia `Job*`. Ocena tylko po `Completed`, przez
uczestnika. Publiczny profil (statystyki Pomagam / Zlecam, przerwane z obiema wersjami): `GET api/users/{id}/profile`.

## Gdzie co leży
`docs/`: `ARCHITEKTURA.md` (szczegóły obszarów), `PLAN-NEGOCJACJE.md` (Kroki 9–12), `PLAN-POWIADOMIENIA.md` (Kroki 13–17),
`PLAN-FRONTEND.md` (F1–F10 + wspólna kolejność), `HISTORIA-KROKOW.md` (pełny stan prac). `dokumentacja/` – dokumentacja
dla ludzi: `ogolna/` (14 rozdziałów + diagramy SVG + PDF), później `szczegolowa/`; po zmianie rozdziału – `zbuduj-pdf.cmd`.
```
Core            Entities, ValueObjects, Enums, Events, Exceptions, Repositories (interfejsy + IUnitOfWork)
Application     Abstractions, DTO, Queries, Commands (+ Handlers), Exceptions, Events, Notifications (handlery zdarzeń,
                NotificationPublisher, kanały, NotificationTextFormatter, IPushSender), Alerts, Security, Time, Extensions
Infrastructure  DAL (DbContext, Converters, Configurations, Repositories, Handlers = query handlery, Migrations), SqlUnitOfWork,
                DbInitializer, Security (JWT, hasła), Outbox, Push (FCM / log), Notifications (e-mail – log), Time, Extensions
Api             Program.cs, Controllers, ErrorHandling/DomainExceptionHandler, Notifications (hub SignalR), ICanHelp.Api.http
Api.Tests       Infrastructure/ApiFactory (kontener, RecordingPushSender), Infrastructure/TestApi (helpery), testy per obszar
.github/workflows/ci.yml   backend: build + testy (z Dockerem); frontend: npm ci, lint, test, build
```
- Zapytania (`GetX`) definiuje Application, handlery są w Infrastructure (czytają z DbContext, `AsNoTracking`). Handlery komend –
  Application (`Commands/Handlers`, repozytoria + `IUnitOfWork`). Rejestracja: Scrutor. Wspólne: `RepositoryExtensions`
  (`GetOrThrowAsync`, `GetActiveOrThrowAsync`, `GetOwnedOrThrowAsync` – cudze = 404, `EnsureCategoryAsync`), `CommandMapping`
  (DTO / tekst z komendy → VO: `ToPrice`, `ToLocation`, `ToOptionalDescription`, `ToTerms`), `AsUtc()`. Zapytania: mapowania
  `AnnouncementMapping` / `ConversationMapping` / `DtoMapping`, lista ogłoszeń `ToListRows()`, strona `TakePage(page, pageSize)`.
- Testy integracyjne: jeden kontener i baza na przebieg, środowisko `Testing`, config przez `UseSetting`, outbox ręcznie
  (`ProcessOutboxAsync()`). Bazy nie czyścimy – każdy test ma własnych użytkowników i filtruje po swoich danych.

## Api w skrócie (szczegóły: `docs/ARCHITEKTURA.md`)
- Kontrolery dziedziczą po `ApiController`: handler wstrzykiwany do akcji (`[FromServices] IQueryHandler<,>` / `ICommandHandler<>`,
  bez mediatora), `null` z query → 404 (`OkOrNotFound`), komenda bez odpowiedzi → 204 (`Send`). Id aktora zawsze z tokenu
  (`CurrentUserId`; token bez poprawnego `sub` odrzuca uwierzytelnianie → 401), pola komend ustawiane przez kontroler mają `[JsonIgnore]`.
- Błędy jako ProblemDetails (`DomainExceptionHandler`, wg klasy bazowej wyjątku – nowego wyjątku nie trzeba nigdzie dopisywać):
  `NotFoundException` → 404, `DomainRuleException`, `AlreadyExistsException`, `ConcurrencyConflict` → 409, inne `CustomExceptions`
  → 400, `InvalidCredentials` → 401, `UserLocked` → 403; `errorCode` = nazwa wyjątku bez „Exception”, zawsze `traceId`.
- Auth: JWT HS256 (`Auth:SigningKey` ≥ 32 bajty, poza Development z env) + refresh tokeny z rotacją. Prywatność: oferty widzi właściciel
  (wszystkie) i pomocnik (swoje), kontakt po akceptacji, wątki tylko dla dwóch uczestników (obcy → 404), cudze zasoby `api/me/*` → 404.
- Endpointy: `api/users` (+ refresh, sign-out), `api/categories`, `api/announcements` (+ offers, images, conversations, contact,
  ratings, like), `api/conversations/{id}`, `api/me/` conversations | notifications (+ hub `/hubs/notifications`) | alerts | presence | devices | ratings (+ `pending`).
  Przykłady w `ICanHelp.Api.http`. Porty 5080/7080, `/health`, Swagger w Development.
- Migracje w `Infrastructure/DAL/Migrations`: `dotnet ef migrations add` działa (Krok 15), ale sprawdź wynik – EF nie zna indeksu
  przestrzennego `IX_Announcements_GeoPoint` (kolumna `GeoPoint`); linie, które go dotykają, usuń.
- Sekrety poza repo (env / user-secrets projektu Api): `Auth:SigningKey`, `Push:Fcm:CredentialsPath` (plik JSON konta serwisowego).

## Komendy
```bash
verify.cmd                                    # wszystko po kroku (Windows) → .verify/report.md; -Quick = bez Dockera
serve-local.cmd                               # build frontu → Api/wwwroot → https://localhost:7080 (PWA, push); -NoBuild
start-all.cmd                                 # to samo + tunel cloudflared (adres dla telefonu); -NoBuild; Ctrl+C = stop
.\scripts\deploy-azure.ps1                    # wdrożenie na Azure (raz -Create zakłada zasoby); wymaga az login
marketing\spot\render-spot.cmd                # spot reklamowy (icanhelp-spot.html) → marketing\spot\out\icanhelp-spot.mp4 (ffmpeg)
node marketing/spot/montage.mjs E:/reklama     # reklama z klipów AI + out/app → out/reklama-16x9.mp4, -pion.mp4 (muzyka.mp3 w folderze = własna)
dokumentacja\zbuduj-pdf.cmd                   # dokumentacja/ogolna/*.md + diagramy → ICanHelp-dokumentacja-ogolna.pdf (Playwright z ICanHelp.Web)
dotnet build
dotnet test                                   # integracyjne wymagają działającego Dockera
dotnet test --filter "Category!=Integration"  # tylko jednostkowe
docker compose up -d                          # SQL Server w Dockerze
dotnet tool restore                           # dotnet-ef z manifestu
dotnet run --project ICanHelp.Api             # http://localhost:5080/swagger; przy starcie migracje + seed
dotnet ef migrations add <Name> -p ICanHelp.Infrastructure -s ICanHelp.Api -o DAL/Migrations
cd ICanHelp.Web && npm ci && npm start        # http://localhost:4200 (proxy /api, /hubs → :5080)
```

## Stan prac (aktualizuj!) – pełna historia: `docs/HISTORIA-KROKOW.md`
- [x] Backend, Kroki 1–15: domena, Api + ProblemDetails, JWT + refresh, ogłoszenia/oferty/oceny, odległość, edycja z rewizjami,
  zdjęcia, wątki negocjacji, powiadomienia (outbox, SignalR), alerty obszar/trasa, push FCM + `api/me/devices`.
  Ostatnia weryfikacja 10.11.2026 (`verify.cmd`): dotnet 468/468 (Core 198, Application 179, integracyjne 91).
- [x] Frontend, F1–F6: szkielet, logowanie, przeglądanie (lista ↔ mapa), dodawanie/edycja, oferty i rozmowy, powiadomienia
  w aplikacji. Ostatnia weryfikacja 10.11.2026: lint + Vitest 182/182 + build zielone.
- [x] F7 – PWA + push (10.11.2026, `verify.cmd`: Vitest 209/209): manifest, ikony, jeden SW `app-sw.js` (FCM + ngsw), instalacja,
  `PushService` → `api/me/devices`. Zostało ręcznie: `firebase` + `vapidKey` w `environment*.ts`, test Android / iPhone przez HTTPS.
- [x] F8 – alerty (12.11.2026, `verify.cmd`: dotnet 468/468, Vitest 250/250): `/profile/alerts` (lista, włącz/wyłącz, usuń),
  obszar / trasa (OpenRouteService), podgląd `/preview`. Zostało ręcznie: `openRouteServiceKey` w `environment*.ts`.
- [ ] **W toku: F10 wdrożenie** = MVP (Augustów / Suwałki). 12.11.2026: API serwuje frontend (`wwwroot`, `serve-local.cmd`),
  PWA + push sprawdzone lokalnie przez HTTPS w Chrome (`verify.cmd`: dotnet 479/479, Vitest 250/250). Android OK (tunel cloudflared). 20.11.2026: hosting Azure za darmo – https://icanhelp-u.azurewebsites.net
  (`scripts/deploy-azure.ps1`: F1 Linux w swedencentral, runtime .NET 10 + `DOTNET_ROLL_FORWARD=Major`, darmowa baza SQL
  w polandcentral z AutoPause – `DbInitializer` czeka do 3 min, aż wybudzi się po pauzie, dane demo, polityka `azure-free-only.policy.json` blokuje płatne zasoby; sekrety
  `%USERPROFILE%\.icanhelp\azure-icanhelp-u.json`). 21.11.2026: plan B1 + Always On i baza Standard S1 (bez usypiania) z kredytu
  Free Trial (200 USD do 20.12.2026, limit wydatków włączony). Przed 20.12.2026: `deploy-azure.ps1 -Sku F1` (F1 + nowa darmowa
  baza, dane demo od nowa – płatnej bazy nie da się zamienić na darmową; outbox co 2 s nie da darmowej bazie zasnąć przy Always On). Dalej: test na telefonach, iPhone.
- [ ] F11 – poprawki po teście autora (`docs/PLAN-FRONTEND.md`) – przed testem z ludźmi. **A (błędy, czytelność) zrobione
  12.11.2026** (kolumna 720 px, logo, zakładki → korzeń, odświeżanie listy, karta i akcje w wątku, Brave; `verify.cmd`: dotnet 479/479, Vitest 259/259).
  **B nawigacja zrobiona 12.11.2026** (zakładki Szukaj · Ulubione · Dodaj · Zlecenia · Konto, dzwonek, „Zapytaj”, fraza
  `phrase` w `GET api/announcements`; `verify.cmd`: dotnet 489/489, Vitest 275/275). **C zrobione 13.11.2026**: autor
  aktualizuje nieaktualną ofertę (`ReviseOffer`, status `Revised`, powiadomienie `OfferRevised`, „Zaktualizuj ofertę”;
  `verify.cmd`: dotnet 507/507, Vitest 281/281; test ręczny Chrome ↔ Brave OK). **D zrobione 13.11.2026** (`activity$`
  hub + push, zmiana każdej oczekującej oferty, Start tylko pomocnik, `ReportDone` + potwierdzenie, powiadomienia `Job*`,
  „Zakończone” zwinięte; `verify.cmd`: dotnet 532/532, Vitest 295/295). **F zrobione 13.11.2026** (bez „nieaktualna”: podgląd zmian +
  „Podtrzymuję ofertę”, ekran „Oceny” + `api/me/ratings`, filtry i układ „Szukaj”, dzwonek w `/conversations/all`;
  `verify.cmd`: dotnet 536/536, Vitest 322/322). **E zrobione 13.11.2026** (Zrezygnuj → Open / Przerwij → `Interrupted`
  z powodem, `JobExits`, oceny po przerwaniu, „Wystaw ponownie”, liczniki `api/users/{id}/reliability`; `verify.cmd`:
  dotnet 574/574, Vitest 342/342). **G zrobione 13.11.2026** (bez ocen po przerwaniu, stanowisko drugiej strony,
  publiczny profil `/users/:id` – Pomagam / Zlecam, `api/users/{id}/profile`; `verify.cmd`: dotnet 581/581, Vitest 352/352). **H zrobione 13.11.2026** (oceny odporne na zmowę: jeden głos na osobę = średnia jej ocen,
  bez zleceń < 30 min i powtórek z tą samą osobą w 7 dni – `Core/Services/ReputationPolicy`, „12 ocen od 9 osób”;
  `verify.cmd`: dotnet 594/594, Vitest 356/356).
  Zostało: test ręczny E + G + H, potem test z ludźmi; hosting (F10) na koniec.
- [x] Refaktoryzacja (bez zmian zachowania i kontraktu API). **R1 backend 14.11.2026**: wspólne kroki handlerów i kontrolerów,
  `OfferTerms`, `Announcement` w 4 plikach, wyjątki wg klasy bazowej (−900 linii; dotnet 610/610). **R2 frontend 15.11.2026**:
  szczegóły i wątek = store + sekcje + czyste funkcje, wspólne listy / okna / komendy API (`verify.cmd -SkipBackend`: Vitest 425/425).
- [x] Przed testem z ludźmi 16.11.2026: kategorie po polsku, dane testowe `DataSeeder` (Development, pusta baza), nowe logo
  (uścisk dłoni) i pomarańczowy kolor główny, motyw jasny / ciemny / systemowy w Konto → Aplikacja, większe Lista / Mapa (dotnet 610/610, Vitest 425/425).
  Potem: dane testowe Łódź / Warszawa ze zdjęciami (`Data/Images`), „Szukaj” bez tytułu, kategorie ze strzałkami
  (`app-scroll-row`), zoom mapy kółkiem (`verify.cmd`: dotnet 610/610, Vitest 434/434). Potem: serduszko na kartach, mapa
  = cała Polska, „Blisko mnie” do 200 km, alerty „cała Polska” (`Country`) i bez kategorii, bez nazwy, podpowiedzi adresu
  (Photon) (`verify.cmd`: dotnet 615/615, Vitest 442/442). 20.11.2026: pasek zakładek zawsze widoczny (bez logowania
  „Zaloguj się” w zakładce), pomoc „Jak to działa?” (`features/help`: złoty przycisk, konta testowe Anna / Marek, filmy YT
  w `help-content.ts`) (Vitest 453/453, e2e 4/4). 22.11.2026: „Informacje prawne” `/about` (prawa autorskie, zasady,
  RODO, licencje – `features/legal/legal-content.ts`), „© 2026 ICanHelp” w Konto → Aplikacja; wdrożone na Azure (Vitest 457/457).
- [x] Dokumentacja ogólna (22.11.2026): `dokumentacja/ogolna/` – 14 rozdziałów, 8 diagramów, PDF ~50 stron. Dalej: szczegółowa.
- [x] RODO (22.11.2026, F10 „Prawne”): zgoda przy rejestracji (`acceptTerms`, `TermsAcceptedAt`) i usunięcie konta
  (`DELETE api/users/me` + hasło, anonimizacja „Konto usunięte”, migracja `UserConsentAndDeletion`; Konto → „Usuń konto”).
  `verify.cmd`: dotnet 645/645 (Core 287, Application 233, integracyjne 125), Vitest 466/466. Wdrożyć na Azure.
- [x] Krok 16 (23.11.2026) – „jestem w okolicy”: `AlertKind.Presence` z `ExpiresAt` (0,5–8 h, jeden na użytkownika, sprzątanie
  w tle), `api/me/presence` (POST → ogłoszenia z 24 h, PUT, DELETE, GET, `nearby`), `alerts/{id}/activate-now`, `helpers-nearby`
  (tylko liczba); migracja `Presence` (`verify.cmd`: dotnet 683/683, Vitest 466/466).
- [ ] F9 (ekran „Jestem w okolicy”) → Krok 17 (Capacitor, sklepy; opcjonalnie lokalizacja w tle)

## Jak pracować z AI (oszczędnie)
- Jedna sesja = jeden krok. Na start: „Przeczytaj CLAUDE.md i docs/PLAN-…md, zrób Krok N” (frontend: Krok FN).
- Podawaj konkretne pliki, zamiast prosić o przeszukanie repo.
- Po kroku: jedna linia w „Stan prac”, szczegóły w `docs/HISTORIA-KROKOW.md` (i `docs/ARCHITEKTURA.md`, jeśli doszedł obszar).
- Sesja lokalna (Windows): AI samo uruchamia `verify.cmd`, czyta `.verify/report.md` i poprawia aż do „WSZYSTKO OK”.
- Sesja w chmurze (bez .NET/Dockera/npm): autor uruchamia `verify.cmd` i pisze „sprawdź raport”; AI czyta raport (logi:
  `.verify/*.log`), poprawia i wpisuje wynik do „Stan prac” i historii. Commit robi autor.
