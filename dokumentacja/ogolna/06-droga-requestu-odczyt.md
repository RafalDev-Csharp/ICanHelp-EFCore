# 6. Droga requestu: odczyt

W poprzednim rozdziale request **zmieniał** dane. Większość ruchu w aplikacji to jednak **czytanie**: lista ogłoszeń,
mapa, szczegóły, wątki, powiadomienia. Odczyt idzie inną, krótszą drogą – i to celowo.

![Zapis i odczyt idą różnymi drogami](diagramy/05-zapis-i-odczyt.svg)

## Przykład: szczegóły ogłoszenia

Anna otwiera swoje ogłoszenie, żeby zobaczyć ofertę Marka.

### 1. Ekran (frontend)

Ekran szczegółów ma swój „magazyn stanu” (`AnnouncementDetailsStore`), który woła
`client.getById(announcementId)` i trzyma wynik w jednym z trzech stanów: **wczytuję** (kręciołek), **gotowe**
(dane na ekranie) albo **nie udało się** (przycisk „Spróbuj ponownie”). Jeśli serwer odpowie 404, ekran pokazuje
„nie znaleziono”.

### 2. Żądanie

```http
GET /api/announcements/3f2a…c41
Authorization: Bearer eyJhbGciOi…        ← opcjonalnie: ten adres jest publiczny
```

Ten endpoint działa **bez logowania** – każdy może obejrzeć ogłoszenie. Token jest jednak doklejany, jeśli
użytkownik jest zalogowany, bo od tego zależy, *co* zobaczy.

### 3. Kontroler (Api)

```csharp
[HttpGet("{announcementId:guid}")]
public async Task<ActionResult<AnnouncementDetailsDto>> GetById(
    Guid announcementId,
    [FromServices] IQueryHandler<GetAnnouncementById, AnnouncementDetailsDto?> handler,
    CancellationToken ct)
    => OkOrNotFound(await handler.HandleAsync(new GetAnnouncementById
    {
        AnnouncementId = announcementId,
        ViewerId = CurrentUserIdOrNull       // id z tokenu albo null dla gościa
    }, ct));
```

`CurrentUserIdOrNull` – id z tokenu albo `null` dla gościa. `OkOrNotFound` – jeśli handler zwrócił `null`, odpowiedź
to **404**, w przeciwnym razie **200** z danymi.

### 4. Handler zapytania (Infrastructure)

```csharp
var announcement = await db.Announcements
    .AsNoTracking()                 // tylko czytamy – EF nie musi śledzić zmian
    .Include(a => a.Offers)
    .Include(a => a.Images)
    .Include(a => a.Changes)
    .Include(a => a.JobExits)
    .AsSplitQuery()                 // kilka prostych zapytań SQL zamiast jednego ogromnego
    .SingleOrDefaultAsync(a => a.Id == id, ct);

if (announcement is null) return null;                    // → 404
...
return announcement.AsDetailsDto(viewerId, isLiked);      // encja → DTO (kształt odpowiedzi)
```

Zauważ różnice względem zapisu: **nie ma transakcji, repozytorium ani `IUnitOfWork`**. Handler zapytania czyta
prosto z `DbContext` (Entity Framework) i od razu buduje odpowiedź.

### 5. Prywatność przy odczycie

`AsDetailsDto(viewerId, …)` decyduje, co trafi do odpowiedzi, korzystając z reguły zapisanej w domenie
(`announcement.GetOffersVisibleTo(viewer)`):

| Kto ogląda | Oferty w odpowiedzi |
|---|---|
| właściciel ogłoszenia (Anna) | wszystkie oferty wszystkich pomocników |
| pomocnik, który złożył ofertę (Marek) | tylko swoje |
| ktokolwiek inny, także gość | pusta lista + liczba pomocników, którzy złożyli oferty |

Tak samo inne prywatne dane: kontakt widać dopiero po przyjęciu oferty, wątek widzą tylko jego dwaj uczestnicy.
Cudzy wątek czy cudze powiadomienie dają **404** – jakby nie istniały (nawet nie zdradzamy, że są).

### 6. Odpowiedź

**200 OK** z JSON-em `AnnouncementDetailsDto`: tytuł, opis, cena, miejsce, zdjęcia (z adresami do pobrania),
oferty widoczne dla tej osoby, historia zmian, czy ogłoszenie jest polubione itd.

## Przykład: lista i mapa („Szukaj”)

Lista ogłoszeń to ten sam schemat, tylko z filtrami w adresie:

```http
GET /api/announcements?latitude=51.76&longitude=19.45&radiusKm=10&phrase=kran&page=1
```

Wszystkie filtry są opcjonalne. Handler (`GetAnnouncementsHandler`):

1. sprawdza filtry (np. promień od 0 do 200 km, fraza do 100 znaków – inaczej **400**),
2. dokłada warunki: kategoria, status, fraza w tytule lub opisie,
3. przy „Blisko mnie” – zostawia ogłoszenia w promieniu i **sortuje od najbliższych**; odległość liczy SQL Server
   na kolumnie typu `geography` z indeksem przestrzennym (szybko, nawet przy wielu ogłoszeniach),
4. bierze **jedną stronę** wyników (`TakePage`: domyślnie 20, najwyżej 100),
5. na końcu dociąga dla każdego wiersza miniaturę i liczbę pomocników (podzapytania SQL) i zwraca listę
   `AnnouncementDto` – z polem `distanceKm`, gdy szukano po odległości.

## Dlaczego odczyt jest zrobiony inaczej niż zapis?

> **Dlaczego tak?**
>
> - **Inne potrzeby.** Zapis musi wczytać *cały* agregat (ogłoszenie z ofertami), bo reguły dotyczą całości.
>   Odczyt listy potrzebuje tylko kilku kolumn z wielu ogłoszeń + miniatury. Wczytywanie pełnych agregatów do listy
>   byłoby marnowaniem czasu i pamięci.
> - **Brak reguł do pilnowania.** Czytanie niczego nie zmienia, więc nie potrzebuje transakcji ani metod domeny.
>   Wystarczy dobrze ułożone zapytanie.
> - **Szybkość.** `AsNoTracking` mówi Entity Frameworkowi: „nie śledź tych obiektów” – mniej pracy dla serwera.
> - **Dlaczego handlery zapytań są w Infrastructure, a nie w Application?** Bo używają wprost Entity Frameworka
>   (zapytania LINQ do bazy, funkcje geograficzne SQL Servera). Gdyby były w Application, trzeba by dla każdego
>   zapytania pisać dodatkowe repozytorium-pośrednika, które niczego nie wnosi. Application tylko *definiuje*
>   zapytanie (`GetAnnouncementById` – jakie parametry, co zwraca), a Infrastructure je *realizuje*.
>
> Koszt: handlerów zapytań nie da się przetestować bez bazy. Dlatego sprawdzają je testy integracyjne na prawdziwym
> SQL Serverze ([rozdział 11](11-testy-i-jakosc.md)).

## DTO – czyli czego nie wysyłamy

Odpowiedzi nigdy nie są „gołymi” encjami z bazy. Zawsze są to **DTO** (Data Transfer Object) – osobne klasy
opisujące dokładnie kształt odpowiedzi. Dzięki temu:

- do klienta nie wyciekną pola wewnętrzne (np. skrót hasła, ścieżka pliku zdjęcia na dysku serwera),
- można zmienić bazę bez zmiany API (i odwrotnie),
- jedna encja może mieć kilka widoków: `UserPublicDto` (dla wszystkich – bez kontaktu) i `UserDto` (dla samego
  siebie – z kontaktem).

## Odświeżanie danych na ekranie

Skoro odczyt to osobne żądanie, skąd ekran Anny wie, że Marek właśnie zmienił ofertę? Z powiadomienia na żywo:
gdy przychodzi powiadomienie dotyczące otwartego ogłoszenia albo wątku, ekran sam wczytuje dane ponownie
(`reloadOnActivity`). Jak powiadomienie dociera do przeglądarki – w [rozdziale 7](07-zdarzenia-i-powiadomienia.md).
