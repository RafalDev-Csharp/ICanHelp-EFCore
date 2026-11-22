# 7. Zdarzenia i powiadomienia – co dzieje się w tle

Marek złożył ofertę i dostał odpowiedź „201 Created” ([rozdział 5](05-droga-requestu-zapis.md)). Teraz Anna powinna
się o tym dowiedzieć: dzwonek w aplikacji, wyskakujący komunikat, a jeśli ma zamkniętą aplikację – push na telefon.
Ten rozdział pokazuje, jak to się dzieje i dlaczego jest zbudowane właśnie tak.

![Od zdarzenia domenowego do powiadomienia na telefonie](diagramy/06-powiadomienia.svg)

## Krok 1. Domena zapisuje, *co się stało*

W metodzie `AddOffer` domena dodaje do listy zdarzeń ogłoszenia notatkę `OfferMade` (kto, na co, za ile, kiedy).
Domena **nie wysyła** niczego – nie wie nawet, że istnieją powiadomienia. Tylko odnotowuje fakt.

Zdarzeń jest kilkanaście, np.: `AnnouncementPublished` (nowe ogłoszenie), `AnnouncementEdited`, `OfferMade`,
`OfferCountered`, `OfferRevised`, `OfferAccepted`, `OfferRejected`, `OfferWithdrawn`, `MessageSent`, `JobStarted`,
`JobDoneReported`, `JobCompleted`, `JobAbandoned`, `JobInterrupted`.

## Krok 2. Zdarzenie trafia do skrzynki nadawczej (outbox)

Przy zapisie (`SqlUnitOfWork`) zdarzenia ze wszystkich zmienionych agregatów są zamieniane na wiersze tabeli
**`OutboxMessages`** – typ zdarzenia + jego dane jako JSON. Dzieje się to **w tej samej transakcji**, co zapis oferty.

„Outbox” to dosłownie *skrzynka nadawcza*: list jest już napisany i leży w skrzynce, ale jeszcze nie wysłany.

## Krok 3. Listonosz co 2 sekundy

W tle działa `OutboxBackgroundService`, który co 2 sekundy uruchamia `OutboxProcessor`:

1. bierze nieprzetworzone wiadomości, **od najstarszej**, paczkami,
2. dla każdej – osobno, w osobnym „zakresie” (własne połączenie z bazą) – odtwarza zdarzenie z JSON-a,
3. woła **wszystkie handlery zdarzeń** tego typu (`IDomainEventHandler<OfferMade>` – może ich być kilka),
4. oznacza wiadomość jako przetworzoną (`ProcessedAt`).

Jeśli handler rzuci wyjątek, wiadomość dostaje `Attempts + 1` i opis błędu, a procesor spróbuje ponownie w następnej
rundzie – maksymalnie 5 razy. Jedna zepsuta wiadomość nie blokuje pozostałych.

## Krok 4. Kto ma dostać powiadomienie?

Handlery zdarzeń są w Application (`Notifications/`). Dwa najważniejsze:

**`TransactionNotificationHandler`** – wszystko, co dotyczy jednej transakcji. Zasada jest prosta:
**powiadomienie dostaje zawsze druga strona, nigdy autor akcji.**

| Zdarzenie | Kto dostaje powiadomienie |
|---|---|
| `OfferMade` – nowa oferta | właściciel ogłoszenia |
| `OfferCountered`, `OfferRevised`, `OfferWithdrawn` | druga strona niż autor oferty |
| `OfferAccepted`, `OfferRejected` | autor oferty (a gdy przyjęto innego – ten pomocnik) |
| `MessageSent` | druga osoba w wątku |
| `AnnouncementEdited` | pomocnicy, którzy mają wątek przy tym ogłoszeniu |
| `JobStarted`, `JobDoneReported` | właściciel |
| `JobCompleted` | pomocnik |
| `JobAbandoned`, `JobInterrupted` | druga strona niż ta, która wyszła |

**`NewAnnouncementAlertHandler`** – reaguje na `AnnouncementPublished` (nowe ogłoszenie). Pyta bazę, czyje
**alerty** pasują: ogłoszenie leży w obszarze alertu, w pasie wzdłuż trasy albo alert obejmuje całą Polskę;
zgadza się kategoria i harmonogram (dni, godziny). Dodatkowo pilnuje, żeby nie zasypać ludzi:

- jedna osoba dostaje jedno powiadomienie o danym ogłoszeniu (z najbliższego alertu),
- powyżej **20 dziennie** – zamiast kolejnych jest jedno zbiorcze „N nowych ogłoszeń”,
- w **ciszy nocnej (22:00–7:00)** powiadomienie zapisuje się na liście, ale nie jest wysyłane na telefon.

## Krok 5. Zapis i wysyłka (`NotificationPublisher`)

Handler podaje „komu i o czym”, a `NotificationPublisher`:

1. **zapisuje** powiadomienie w tabeli `Notifications` (to ono pojawia się później na liście pod dzwonkiem),
2. po zapisie **wysyła** je wszystkimi kanałami naraz (`CompositeNotificationSender`):

| Kanał | Kiedy działa | Jak |
|---|---|---|
| **SignalR** | aplikacja jest otwarta | serwer trzyma z przeglądarką stałe połączenie (`/hubs/notifications`) i „wpycha” powiadomienie natychmiast |
| **Push (FCM)** | aplikacja zamknięta, telefon w kieszeni | serwer wysyła wiadomość do Firebase Cloud Messaging, a ten dostarcza ją na urządzenia odbiorcy |

Treść (tytuł, tekst, link) układa `NotificationTextFormatter` – po polsku, z ceną „120 zł” i odległością „2,5 km”.

## Krok 6. Na ekranie Anny (frontend)

- **Aplikacja otwarta:** `NotificationsService` dostaje powiadomienie przez SignalR → zwiększa licznik na dzwonku →
  pokazuje komunikat z przyciskiem „Pokaż” → jeśli Anna ma właśnie otwarte to ogłoszenie, ekran sam przeładowuje dane.
- **Aplikacja zamknięta:** service worker (`app-sw.js` – kawałek aplikacji, który działa w tle przeglądarki)
  odbiera push i pokazuje systemowe powiadomienie. Kliknięcie otwiera aplikację na właściwym ekranie.
- **Później:** lista pod dzwonkiem (`GET api/me/notifications`) pokazuje wszystko, także to, co przyszło
  w nocy albo gdy telefon był wyłączony. Można oznaczyć jako przeczytane – pojedynczo albo wszystkie.

## Dlaczego tak, a nie prościej?

Najprostsze rozwiązanie to wysłać powiadomienie od razu w handlerze komendy, zaraz po zapisie oferty. Ma ono jednak
trzy poważne wady:

> **Dlaczego outbox?**
>
> 1. **Zgubione powiadomienia.** Oferta zapisana, a wysyłka się nie udała (Firebase chwilowo nie odpowiada,
>    serwer się zrestartował) → Anna nigdy się nie dowie. W outboksie wiadomość czeka i zostanie wysłana
>    przy następnej próbie.
> 2. **Fałszywe powiadomienia.** Gdyby wysyłać *przed* zatwierdzeniem transakcji, a zapis by się nie udał –
>    Anna dostałaby powiadomienie o ofercie, której nie ma. Outbox zapisuje się razem ze zmianą, więc to niemożliwe.
> 3. **Wolna odpowiedź.** Wysyłka pushy do kilku urządzeń trwa. Marek nie musi na to czekać – dostaje odpowiedź
>    od razu, a reszta dzieje się w tle.
>
> Cena: powiadomienie przychodzi z opóźnieniem do ~2 sekund. Dla tej aplikacji to bez znaczenia.

> **Dlaczego handlery muszą być „idempotentne”?** Outbox gwarantuje, że wiadomość zostanie obsłużona *co najmniej*
> raz – w rzadkim przypadku dwa razy (np. powiadomienie zapisane, a oznaczenie „przetworzone” się nie udało).
> Dlatego powiadomienie pamięta, z którego zdarzenia powstało (`SourceEventId`), a baza ma unikalny indeks na parze
> (odbiorca, zdarzenie). Druga próba po prostu nic nie zrobi – zamiast wysłać duplikat.

> **Dlaczego trzy miejsca (lista, SignalR, push)?** Każde ma inną rolę. **Lista w bazie** to źródło prawdy –
> nawet gdy oba kanały zawiodą, powiadomienie czeka pod dzwonkiem. **SignalR** daje natychmiastową reakcję, gdy
> ktoś patrzy na ekran. **Push** dociera, gdy aplikacja jest zamknięta. Push jest opcjonalny: bez zgody
> użytkownika albo bez klucza Firebase na serwerze po prostu się nie wysyła, a reszta działa dalej.
