# 5. Droga requestu: zapis („Złóż ofertę”)

Ten rozdział idzie krok po kroku za jednym kliknięciem: **Marek składa ofertę na ogłoszenie Anny**. Po drodze
odwiedzimy wszystkie warstwy. Każda inna komenda (przyjęcie oferty, wysłanie wiadomości, rozpoczęcie pracy…)
przechodzi tę samą drogę – zmienia się tylko metoda domeny w środku.

![Droga komendy „Złóż ofertę” przez wszystkie warstwy](diagramy/04-droga-zapisu.svg)

## Krok 1. Ekran: formularz i komenda (frontend)

Marek jest na ekranie szczegółów ogłoszenia i klika **Złóż ofertę**. Ekran woła serwis `OffersService.make(...)`,
który:

1. otwiera okno z formularzem (cena, termin od–do, wiadomość),
2. z wypełnionego formularza robi obiekt **komendy** `MakeOffer`,
3. wysyła ją przez wygenerowanego klienta API: `client.postOffer(announcementId, command)`,
4. owija to w `ApiCommands.send(..., 'Oferta wysłana.')` – po sukcesie pokaże zielony komunikat.

Klient `AnnouncementsClient` nie jest pisany ręcznie. Generuje go narzędzie **NSwag** z opisu API (Swagger) – każda
akcja kontrolera ma swoją metodę w TypeScripcie z dokładnymi typami. Gdy backend zmieni kształt danych, wystarczy
przegenerować klienta (`npm run api`), a błędy typów pokażą, które ekrany trzeba poprawić.

## Krok 2. Interceptory: token i błędy (frontend)

Zanim żądanie wyjdzie z przeglądarki, przechodzi przez **interceptory** – funkcje, które Angular woła dla każdego
żądania HTTP:

- **`authInterceptor`** dokleja nagłówek `Authorization: Bearer <token>` (dowód, kim jest Marek). Jeśli token zaraz
  wygaśnie, najpierw go odświeża; jeśli serwer odpowie 401, odświeża raz i ponawia żądanie.
- **`errorInterceptor`** czeka na odpowiedź. Jeśli to błąd, czyta jego kod (`errorCode`) i pokazuje komunikat
  po polsku. Dzięki temu żaden ekran nie musi sam obsługiwać błędów.

## Krok 3. Żądanie HTTP

Przez sieć idzie mniej więcej coś takiego:

```http
POST /api/announcements/3f2a…c41/offers
Authorization: Bearer eyJhbGciOiJIUzI1NiIs…
Content-Type: application/json

{
  "price": { "amount": 120, "currency": "PLN" },
  "proposedStart": "2026-11-23T16:00:00Z",
  "proposedEnd":   "2026-11-23T18:00:00Z",
  "message": "Wymienię uszczelkę, mam części."
}
```

Zwróć uwagę, czego **nie ma** w treści: id Marka. Kto składa ofertę, serwer odczyta z tokenu – z ciała żądania by
tego nie przyjął.

## Krok 4. Serwer: potok middleware (Api)

Żądanie trafia do ASP.NET Core i przechodzi przez **potok** (pipeline) skonfigurowany w `Program.cs`. Kolejność
ma znaczenie:

1. **Obsługa wyjątków** – „siatka bezpieczeństwa”: jeśli cokolwiek dalej rzuci wyjątek, zamieni go na porządną
   odpowiedź z błędem ([rozdział 8](08-logowanie-prywatnosc-bledy.md)).
2. **Pliki frontendu** – adresy `/api/...` ten krok przepuszcza dalej.
3. **Uwierzytelnienie** (`UseAuthentication`) – „kim jesteś?”: sprawdza podpis tokenu, datę ważności i id
   użytkownika w środku.
4. **Autoryzacja** (`UseAuthorization`) – „czy możesz?”: akcja ma atrybut `[Authorize]`, więc bez ważnego tokenu
   kończy się tu odpowiedzią **401**.
5. **Routing do kontrolera** – adres `POST api/announcements/{id}/offers` pasuje do akcji `PostOffer`.

## Krok 5. Kontroler (Api)

ASP.NET zamienia JSON na obiekt `MakeOffer` i woła akcję kontrolera. Handler komendy przychodzi jako parametr
(`[FromServices]`) – kontroler nic nie liczy, tylko łączy HTTP z resztą aplikacji:

```csharp
[HttpPost("{announcementId:guid}/offers")]
[Authorize]
public async Task<ActionResult<CreatedDto>> PostOffer(
    Guid announcementId,
    [FromBody] MakeOffer command,
    [FromServices] ICommandHandler<MakeOffer> handler,
    CancellationToken cancellationToken)
{
    var offerId = Guid.NewGuid();
    await handler.HandleAsync(
        command with
        {
            AnnouncementId = announcementId,   // z adresu
            OfferId = offerId,                 // nowy identyfikator
            HelperId = CurrentUserId           // z tokenu – nigdy z treści żądania
        },
        cancellationToken);

    return CreatedAtAction(nameof(GetById), new { announcementId }, new CreatedDto(offerId));
}
```

Trzy rzeczy uzupełnia kontroler: id ogłoszenia (z adresu), id nowej oferty (nowy Guid) i **id pomocnika z tokenu**
(`CurrentUserId`). Te pola w komendzie mają `[JsonIgnore]` – nawet gdyby ktoś je wysłał w JSON-ie, zostaną pominięte.

> **Dlaczego id aktora zawsze z tokenu?** Gdyby serwer wierzył polu `helperId` z ciała żądania, każdy mógłby złożyć
> ofertę „w imieniu” innej osoby. Token jest podpisany przez serwer, więc nie da się go podrobić.
>
> **Dlaczego id oferty tworzy kontroler?** Bo wtedy od razu można je zwrócić klientowi – bez dodatkowego czytania
> z bazy po zapisie. Guid jest unikalny, więc nie trzeba czekać, aż nada go baza.

## Krok 6. Handler komendy (Application)

`MakeOfferHandler` to przepis na przypadek użycia „złóż ofertę” (w skrócie: `ct` zamiast `cancellationToken`):

```csharp
public async Task HandleAsync(MakeOffer command, CancellationToken ct = default)
{
    // 1. dane z komendy → obiekty domeny (sprawdzone przed transakcją)
    var terms = command.ToTerms();

    // 2. wszystko poniżej w jednej transakcji
    await unitOfWork.ExecuteAsync(async () =>
    {
        // użytkownik istnieje i nie jest zablokowany; ogłoszenie istnieje (inaczej 404)
        await users.GetActiveOrThrowAsync(command.HelperId, ct);
        var announcement = await announcements.GetOrThrowAsync(command.AnnouncementId, ct);

        var now = clock.UtcNow;
        var helperId = new UserId(command.HelperId);

        // 3. REGUŁY – w domenie
        announcement.AddOffer(new Id(command.OfferId), helperId, terms, now);

        // 4. oferta zawsze ma wątek rozmowy – załóż go, jeśli jeszcze nie ma
        await conversations.GetOrStartAsync(announcement, helperId, Id.New(), now, ct);
    }, ct);
}
```

1. **Najpierw dane wejściowe.** `ToTerms()` zamienia dane z komendy na obiekty domeny (`Price`, `Description`)
   i składa z nich `OfferTerms`. Za długa wiadomość czy zła waluta kończą się błędem, zanim cokolwiek dotknie bazy.
2. **Potem transakcja.** Wczytanie użytkownika i ogłoszenia (brak → **404**).
3. **Reguły biznesowe** – tylko w domenie: w metodzie `AddOffer` ([rozdział 4](04-model-domeny.md)) i w konstruktorze
   oferty, który sprawdza warunki (cena > 0, koniec po początku, start nie w przeszłości). Złamana reguła
   (np. oferta na własne ogłoszenie) → **409**.
4. **Wątek rozmowy** – oferta zawsze ma wątek, więc jeśli Marek jeszcze nie pytał, wątek powstaje teraz.

> **Dlaczego handler jest taki krótki?** Bo jego rola to tylko *orkiestracja*: wczytaj, wywołaj domenę, zapisz.
> Gdyby reguły były w handlerze, każdy handler musiałby je powtarzać (oferta, kontroferta, zmiana oferty…),
> a test reguły wymagałby bazy. Wspólne kroki (np. `GetOrThrowAsync` – „wczytaj albo 404”) są w jednym miejscu
> (`RepositoryExtensions`), więc handlery się nie powtarzają.

## Krok 7. Transakcja i zapis (Infrastructure)

`unitOfWork.ExecuteAsync(...)` to `SqlUnitOfWork`:

1. otwiera **transakcję** w SQL Server,
2. wykonuje kod handlera (krok 6),
3. **przenosi zdarzenia domenowe do outboksa** – `OfferMade` zapisane przez `AddOffer` staje się wierszem
   w tabeli `OutboxMessages`,
4. `SaveChanges` – Entity Framework zamienia zmiany w obiektach na polecenia SQL (`INSERT` oferty, wątku i wiadomości
   outboksa),
5. **zatwierdza** transakcję. Jeśli cokolwiek po drodze się nie uda – wycofuje wszystko.

Jeśli w tym samym czasie ktoś inny zmienił to samo ogłoszenie (np. Anna je edytowała), baza to wykryje (token
współbieżności `Revision`) i całość kończy się błędem **409** „równoczesna zmiana” – zamiast po cichu nadpisać
cudzą zmianę.

> **Dlaczego zdarzenie zapisuje się w tej samej transakcji?** Bo wtedy są tylko dwie możliwości: zapisało się
> *i* oferta, *i* informacja „wyślij powiadomienie” – albo nic. Nie ma sytuacji „oferta jest, a Anna nigdy się
> nie dowie” ani „Anna dostała powiadomienie o ofercie, której nie ma”. Więcej w [rozdziale 7](07-zdarzenia-i-powiadomienia.md).

## Krok 8. Odpowiedź

Kontroler zwraca **201 Created** z nagłówkiem `Location` (gdzie można zobaczyć wynik) i treścią:

```json
{ "id": "9b1e…07d" }
```

Na froncie `ApiCommands` pokazuje komunikat „Oferta wysłana.”, ekran przeładowuje dane, a aplikacja proponuje
włączenie pushy („Powiadomić Cię, gdy zleceniodawca odpowie?”).

## Krok 9. W tle: powiadomienie dla Anny

Odpowiedź do Marka już poszła, ale praca trwa dalej: w ciągu ~2 sekund usługa w tle znajdzie nowy wiersz
w outboksie i wyśle Annie powiadomienie „Nowa oferta: 120 zł”. To temat [rozdziału 7](07-zdarzenia-i-powiadomienia.md).

## A co, jeśli coś pójdzie nie tak?

| Sytuacja | Gdzie wykryta | Wyjątek | Odpowiedź |
|---|---|---|---|
| brak tokenu / token nieważny | middleware (krok 4) | — | **401** |
| za długa wiadomość (złe dane wejściowe) | `ToTerms()` (krok 6) | `InvalidDescriptionException` | **400** |
| ogłoszenie nie istnieje | repozytorium (krok 6) | `AnnouncementNotFoundException` | **404** |
| cena 0, koniec przed początkiem, oferta na własne ogłoszenie, ogłoszenie już nie jest otwarte, druga oczekująca oferta | domena (krok 6) | `DomainRuleException` | **409** |
| ktoś równocześnie zmienił ogłoszenie | baza (krok 7) | `ConcurrencyConflictException` | **409** |
| nieprzewidziany błąd (np. baza nie odpowiada) | dowolne miejsce | inny | **500** (bez szczegółów) |

Każdy błąd wraca w tym samym formacie (ProblemDetails) z polem `errorCode`, np. `"DomainRule"`, a front zamienia go
na komunikat po polsku. Transakcja jest wtedy wycofana – w bazie nie zostaje nic „w połowie”.

## Podsumowanie: kto za co odpowiada

| Warstwa | Odpowiedzialność w tym przykładzie |
|---|---|
| Frontend | formularz → komenda → wywołanie klienta API; token; komunikaty |
| Api | HTTP → komenda; tożsamość z tokenu; kod odpowiedzi |
| Application | kolejność kroków: walidacja → wczytanie → domena → wątek |
| Core | **reguły**: czy wolno złożyć ofertę; zdarzenie `OfferMade` |
| Infrastructure | transakcja, SQL, outbox |
