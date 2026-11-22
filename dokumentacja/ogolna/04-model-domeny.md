# 4. Model domeny

**Domena** to świat, którym zajmuje się aplikacja: ogłoszenia, oferty, zlecenia, oceny. **Model domeny** to ten
świat przepisany na klasy w `ICanHelp.Core` – razem z regułami, które w nim obowiązują. Ten rozdział pokazuje
najważniejsze pojęcia bez wchodzenia w każde pole.

## Agregat – „pudełko”, które pilnuje porządku

Kluczowe słowo to **agregat**: grupa obiektów, które zawsze zmieniają się razem i mają jednego „szefa” (korzeń).
Z zewnątrz rozmawia się **tylko z korzeniem**, a on pilnuje reguł dla całości.

Przykład: ogłoszenie i jego oferty. Reguła „po przyjęciu jednej oferty pozostałe oczekujące zostają odrzucone”
dotyczy wielu ofert naraz. Gdyby każdą ofertę można było zmieniać osobno, nikt by tej reguły nie pilnował. Dlatego
`Offer` nie ma publicznego konstruktora – ofertę tworzy i zmienia tylko ogłoszenie: `announcement.AddOffer(...)`,
`announcement.AcceptOffer(...)`.

> **Dlaczego tak?** Agregat to granica spójności. Wszystko w środku zapisuje się w jednej transakcji, więc nigdy
> nie powstanie stan „dwie przyjęte oferty na jedno ogłoszenie”. A ponieważ reguły są w metodach korzenia,
> nie da się ich obejść – nawet przez pomyłkę w nowym kodzie.

## Najważniejsze pojęcia

| Pojęcie (klasa) | Co to jest | Rodzaj |
|---|---|---|
| **Użytkownik** (`User`) | konto: login, imię i nazwisko, hasło (tylko skrót), dane kontaktowe | agregat |
| **Ogłoszenie** (`Announcement`) | problem do rozwiązania: tytuł, opis, kategoria, budżet, miejsce, status | **agregat – serce aplikacji** |
| ↳ **Oferta** (`Offer`) | propozycja: cena, termin od–do, wiadomość, kto zaproponował, status | część ogłoszenia |
| ↳ **Zdjęcie** (`Image`) | do 5 na ogłoszenie; pierwsze = miniatura | część ogłoszenia |
| ↳ **Zmiana** (`AnnouncementChange`) | historia edycji: która rewizja, kiedy, które pola | część ogłoszenia |
| ↳ **Wyjście ze zlecenia** (`JobExit`) | rezygnacja albo przerwanie: kto, dlaczego, stanowisko drugiej strony | część ogłoszenia |
| **Rozmowa** (`Conversation`) | wątek jednego pomocnika z właścicielem ogłoszenia + wiadomości | agregat |
| **Ocena** (`Rating`) | 1–5 i komentarz; raz na ogłoszenie od każdej strony | agregat |
| **Kategoria** (`Category`) → **Podkategoria** | np. Hydraulika → Cieknący kran / spłuczka | agregat |
| **Powiadomienie** (`Notification`) | „masz nową ofertę” – dla jednej osoby, przeczytane / nie | agregat |
| **Alert** (`AnnouncementAlert`) | „powiadom mnie o nowych ogłoszeniach” w obszarze / na trasie / w kraju | agregat |
| **Urządzenie** (`UserDevice`) | telefon / przeglądarka zarejestrowana do pushy | agregat |
| **Refresh token** (`RefreshToken`) | „klucz do odnowienia logowania” (rozdział 8) | agregat |
| **Polubienia** (`LikedAnnouncement`, `LikedUser`) | ulubione ogłoszenia i osoby | proste wpisy |

Ogłoszenie ma tyle odpowiedzialności, że jego klasa jest podzielona na cztery pliki (`partial class`):
`Announcement.cs` (treść, edycja), `.Images.cs` (zdjęcia), `.Negotiation.cs` (oferty, rozmowa),
`.Job.cs` (realizacja, wyjścia, oceny).

## Obiekty wartości

Obok encji są **obiekty wartości** – małe „klocki” z własną walidacją, np.:

- `Price` – kwota i waluta (kwota > 0),
- `Location` – szerokość i długość geograficzna (w poprawnym zakresie),
- `Description`, `Email`, `PhoneNumber`, `UserName` – tekst o dozwolonej długości i formacie,
- `Rate` – ocena od 1 do 5,
- `OfferTerms` – warunki oferty razem: cena, termin od–do, wiadomość,
- `Id`, `UserId` – identyfikatory (żeby nie pomylić id ogłoszenia z id użytkownika – to różne typy).

Obiekt wartości **nie da się utworzyć z błędnymi danymi** – konstruktor rzuca wyjątek. Dzięki temu reszta kodu
nie musi co chwilę sprawdzać, czy cena nie jest ujemna.

## Życie ogłoszenia – statusy

![Statusy ogłoszenia i przejścia między nimi](diagramy/03-statusy.svg)

| Status | Znaczenie | Kto przenosi dalej |
|---|---|---|
| `Open` – Otwarte | czeka na oferty; można pytać, negocjować, edytować | przyjęcie oferty (druga strona niż jej autor) |
| `Accepted` – Przyjęte | wybrano pomocnika; widać kontakt | pomocnik: **Rozpocznij**; właściciel: **Potwierdź wykonanie** (gdy pominięto start) |
| `InProgress` – W trakcie | praca trwa | pomocnik: **Zgłoś wykonanie** (informacja); właściciel: **Potwierdź wykonanie** |
| `Completed` – Zakończone | zrobione; można się oceniać | — (koniec) |
| `Cancelled` – Anulowane | właściciel zdjął ogłoszenie (z Open lub Accepted) | — (koniec) |
| `Interrupted` – Przerwane | ktoś przerwał trwającą pracę (z powodem) | — (koniec; bez ocen) |

Jest też droga „wstecz”: z `Accepted` każda strona może **zrezygnować** – ogłoszenie wraca do `Open`, a ten pomocnik
nie może już złożyć na nie oferty.

> **Dlaczego jeden status zamiast kilku pól typu „tak/nie”?** Przy polach `IsAccepted`, `IsStarted`, `IsCompleted`,
> `IsCancelled` istnieje 16 kombinacji, z czego większość nie ma sensu („anulowane i zakończone”?). Jeden status
> ma dokładnie tyle wartości, ile jest prawdziwych stanów, a przejścia między nimi są jawne w metodach.

## Życie oferty

| Status | Znaczenie |
|---|---|
| `Pending` – Oczekuje | czeka na odpowiedź drugiej strony |
| `Accepted` – Przyjęta | druga strona się zgodziła → ogłoszenie przechodzi w `Accepted` |
| `Rejected` – Odrzucona | druga strona odmówiła (albo przyjęto ofertę innego pomocnika) |
| `Withdrawn` – Wycofana | autor się wycofał |
| `Countered` – Zastąpiona kontrofertą | druga strona odpowiedziała innymi warunkami (powstała nowa oferta) |
| `Revised` – Zmieniona przez autora | autor sam poprawił warunki, zanim druga strona odpowiedziała |
| `Abandoned` – Porzucona | zlecenie zerwane przed startem (rezygnacja) |

Kluczowe reguły negocjacji:

- **Przyjąć, odrzucić albo skontrować może tylko druga strona** niż autor oferty. Wycofać i zmienić – tylko autor.
- Jeden pomocnik ma **najwyżej jedną oczekującą ofertę** na ogłoszenie (kolejną robi się kontrofertą albo zmianą).
- Kontroferta to **nowa oferta wskazująca poprzednią** (`ParentOfferId`) – dzięki temu widać całą historię negocjacji.
- Oferta pamięta **rewizję ogłoszenia**, na którą odpowiadała. Gdy właściciel zmieni ogłoszenie, starsze oferty są
  *nieaktualne* i nie da się ich przyjąć bez potwierdzenia przez autora.

## Rozmowa

Każdy pomocnik ma z właścicielem ogłoszenia **jeden wątek** (`Conversation`). Wątek powstaje przy pierwszym pytaniu
albo przy pierwszej ofercie. W wątku są wiadomości, a na osi czasu widać też oferty i zmiany ogłoszenia.

Kto może pisać, zależy od stanu ogłoszenia: gdy jest otwarte – każdy pomocnik w swoim wątku; po przyjęciu oferty –
tylko wybrany pomocnik; po zakończeniu – nikt (wątek tylko do odczytu).

## Zdarzenia domenowe

Gdy w domenie dzieje się coś ważnego, korzeń agregatu **zapisuje zdarzenie**: `OfferMade` (złożono ofertę),
`OfferAccepted`, `MessageSent`, `JobStarted`, `JobCompleted` itd. Zdarzenie to tylko notatka „co się stało” –
domena nie wysyła powiadomień sama. Co dalej dzieje się z tymi notatkami, opisuje
[rozdział 7](07-zdarzenia-i-powiadomienia.md).

## Jak wygląda reguła w kodzie

Tak wygląda (w skrócie) metoda, którą pomocnik składa ofertę – cała logika „wolno / nie wolno” jest tutaj:

```csharp
public Offer AddOffer(Id offerId, UserId helperId, OfferTerms terms, DateTime createdAtUtc)
{
    // tylko otwarte ogłoszenie
    EnsureStatus(AnnouncementStatus.Open, "receive offers");

    // nie na własne ogłoszenie
    if (helperId == OwnerId)
        throw new DomainRuleException("The owner cannot make an offer on his own announcement.");

    // nie po własnej rezygnacji z tego zlecenia
    if (HasLeftJob(helperId))
        throw new DomainRuleException("...");

    // najwyżej jedna oczekująca oferta tego pomocnika
    if (_offers.Any(o => o.HelperId == helperId && o.Status == OfferStatus.Pending))
        throw new DomainRuleException("This helper already has a pending offer. ...");

    // konstruktor oferty sprawdza warunki: cena > 0, koniec po początku, start nie w przeszłości
    var offer = new Offer(offerId, Id, helperId, OfferParty.Helper, terms, createdAtUtc,
        parentOfferId: null, Revision);
    _offers.Add(offer);

    // notatka „złożono ofertę” – z niej powstanie powiadomienie (rozdział 7)
    AddDomainEvent(new OfferMade(Id, offer.Id, OwnerId, helperId, ...));
    return offer;
}
```

Zwróć uwagę: nie ma tu ani słowa o bazie danych, HTTP czy powiadomieniach. Tylko reguły.
