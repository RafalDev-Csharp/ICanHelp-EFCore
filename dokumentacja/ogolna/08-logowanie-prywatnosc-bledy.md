# 8. Logowanie, prywatność, błędy

Trzy tematy, które dotyczą *każdego* requestu: **kto** go wysyła, **co** wolno mu zobaczyć i **jak** wraca
informacja, że coś poszło nie tak.

## Konto i hasło

Rejestracja (`POST api/users/sign-up`) tworzy konto. Hasła **nie zapisujemy** – w bazie jest tylko jego *skrót*
(hash) zrobiony algorytmem PBKDF2 (ten sam, którego używa ASP.NET Core Identity). Przy logowaniu serwer liczy skrót
z podanego hasła i porównuje skróty. Nawet ktoś z dostępem do bazy nie odczyta haseł.

Bez **zgody na zasady korzystania i politykę prywatności** (pole w formularzu, w API `acceptTerms: true`) konta nie da
się założyć. Serwer zapisuje datę zgody – to dowód wymagany przez RODO.

## Usunięcie konta

W zakładce Konto jest przycisk **„Usuń konto”** (ostrzeżenie, potem hasło) → `DELETE api/users/me`. Co się dzieje:

| Dane | Co się z nimi dzieje |
|---|---|
| imię i nazwisko, nazwa, e-mail, telefon, adres, opis, hasło | **zastąpione** – konto nazywa się teraz „Konto usunięte” |
| sesje, urządzenia do pushy, alerty, powiadomienia, polubienia | **skasowane** |
| własne otwarte ogłoszenia, oczekujące oferty | anulowane / wycofane (druga strona dostaje zwykłe powiadomienie) |
| zakończone zlecenia, oferty, wiadomości, oceny | **zostają** w historii drugiej strony, podpisane „Konto usunięte” |
| trwające zlecenie (przyjęte / w trakcie) | **blokuje** usunięcie – najpierw rezygnacja albo przerwanie |

> **Dlaczego „anonimizacja”, a nie skasowanie wiersza z bazy?** Na konto wskazują oferty, wiadomości i oceny innych
> osób. Gdyby zniknęło, druga strona straciłaby historię swoich zleceń, a jej oceny przestałyby się zgadzać. RODO
> wymaga usunięcia *danych osobowych* – a te znikają. Zostaje pusty „szkielet” konta bez niczego, co wskazuje na
> konkretnego człowieka.

## Dwa tokeny: krótki i długi

Logowanie (`POST api/users/sign-in`, e-mail + hasło) zwraca dwa „klucze”:

| Token | Do czego | Ważność | Gdzie trzymany |
|---|---|---|---|
| **access token** (JWT) | dołączany do *każdego* żądania: `Authorization: Bearer …` | **1 godzina** | przeglądarka (`localStorage`) |
| **refresh token** | tylko do zdobycia nowego access tokenu, gdy stary wygasa | **30 dni** | przeglądarka; w bazie – tylko jego skrót |

![Logowanie, użycie tokenu i odświeżanie](diagramy/07-logowanie.svg)

### Co jest w access tokenie

JWT (JSON Web Token) to krótki tekst z trzech części: nagłówek, treść i **podpis**. W treści są m.in.:
`sub` – id użytkownika, `unique_name` – login, `role` – rola (User / Admin), data wygaśnięcia.
Podpis powstaje z tajnego klucza (`Auth:SigningKey`), który zna tylko serwer. Przy każdym żądaniu serwer sprawdza
podpis i datę – jeśli ktoś zmieni choćby jeden znak w treści (np. podmieni id), podpis przestanie się zgadzać.

> **Dlaczego JWT?** Serwer nie musi przy każdym żądaniu szukać w bazie „czy ta sesja istnieje” – wszystko, czego
> potrzebuje, jest w podpisanym tokenie. To szybkie i proste. Wadą JWT jest to, że raz wydanego tokenu nie da się
> „cofnąć” przed wygaśnięciem – dlatego jest krótki (godzina), a do długiego trzymania sesji służy refresh token,
> który *można* unieważnić w bazie.

### Odświeżanie i rotacja

Frontend (`authInterceptor`) pilnuje tokenów sam: gdy access token zaraz wygaśnie, przed wysłaniem żądania woła
`POST api/users/refresh` z refresh tokenem i dostaje **nową parę**. Stary refresh token zostaje w tym momencie
**unieważniony** – to nazywa się *rotacją*. Jedna sesja = jeden aktualny refresh token.

Jeśli ktoś użyje refresh tokenu, który był już wymieniony:

- w ciągu minuty – to pewnie wyścig dwóch kart przeglądarki; odpowiedź 401, nic więcej,
- później – to znak, że token **wyciekł** (ktoś go skopiował). Serwer unieważnia wtedy **wszystkie** sesje tego
  użytkownika – złodziej traci dostęp, a prawdziwy użytkownik loguje się ponownie.

Wylogowanie (`POST api/users/sign-out`) unieważnia refresh token tej sesji.

> **Dlaczego w bazie tylko skrót refresh tokenu?** Z tego samego powodu co przy hasłach: wyciek kopii bazy nie
> daje nikomu działających sesji.

### Tożsamość w kodzie

Po stronie serwera `UseAuthentication` sprawdza token i ustawia „kim jest użytkownik”. Kontroler odczytuje id przez
`CurrentUserId` i **zawsze** wpisuje je do komendy sam ([rozdział 5](05-droga-requestu-zapis.md)). Token bez
poprawnego id jest odrzucany już na wejściu (401).

Połączenie SignalR też wymaga logowania – przeglądarka nie potrafi dodać nagłówka do połączenia WebSocket, więc
token jedzie w adresie (`?access_token=…`), tylko dla ścieżek `/hubs`.

## Prywatność – kto co widzi

Zasady są zapisane w domenie i API, nie tylko ukryte w ekranach. Nawet ktoś, kto wyśle żądanie ręcznie, nie dostanie
cudzych danych.

| Dane | Kto widzi |
|---|---|
| ogłoszenia, zdjęcia, kategorie, oceny, publiczny profil | wszyscy, także niezalogowani |
| oferty przy ogłoszeniu | właściciel – wszystkie; pomocnik – tylko swoje; inni – tylko liczbę pomocników |
| wątek rozmowy | tylko jego dwaj uczestnicy (obcy dostaje **404** – jakby wątek nie istniał) |
| telefon i e-mail drugiej strony | tylko uczestnicy, dopiero **po przyjęciu oferty** |
| pełne dane konta (kontakt, rola) | tylko sam właściciel konta (`GET api/users/me`) i administrator |
| moje powiadomienia, alerty, urządzenia, oceny do wystawienia (`api/me/*`) | tylko ja; cudze id → **404** |
| moja pozycja z GPS | nikt – przeglądarka pobiera ją tylko po kliknięciu (np. „Blisko mnie”) i służy do wyszukiwania |

> **Dlaczego 404, a nie 403 („brak dostępu”)?** Odpowiedź 403 zdradzałaby, że zasób *istnieje*. 404 nie mówi nic –
> nie da się w ten sposób sprawdzać, jakie wątki czy alerty mają inni.

## Błędy – zawsze w tym samym formacie

Każdy błąd z API wraca jako **ProblemDetails** (standard RFC 9457) – ten sam kształt JSON-a niezależnie od tego,
gdzie powstał:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Business rule violated",
  "status": 409,
  "detail": "The owner cannot make an offer on his own announcement.",
  "instance": "POST /api/announcements/3f2a…c41/offers",
  "errorCode": "DomainRule",
  "traceId": "00-4bf92f…-01"
}
```

### Skąd serwer wie, jaki kod zwrócić

Kod HTTP wynika z **klasy bazowej wyjątku**, który rzuciła domena albo handler. Zamienia go `DomainExceptionHandler`:

| Wyjątek (klasa bazowa) | Znaczenie | Kod |
|---|---|---|
| `…NotFoundException` | czegoś nie ma (albo jest cudze) | **404** |
| `DomainRuleException` | złamana reguła biznesowa | **409** |
| `AlreadyExistsException` | „już istnieje” (zajęty e-mail, druga ocena) | **409** |
| `ConcurrencyConflictException` | ktoś równocześnie zmienił to samo | **409** |
| `InvalidCredentialsException`, `InvalidRefreshTokenException` | złe hasło / nieważny token | **401** |
| `UserLockedException` | konto zablokowane | **403** |
| inne wyjątki domeny (`Invalid…Exception`) | złe dane wejściowe | **400** |
| każdy inny wyjątek | błąd programu | **500** – bez szczegółów (są w logu serwera) |

`errorCode` to nazwa wyjątku bez słowa „Exception” (np. `DomainRule`, `InvalidEmail`, `AnnouncementNotFound`).
`traceId` pozwala znaleźć to konkretne żądanie w logach serwera.

> **Dlaczego według klasy bazowej?** Nowy wyjątek (np. `InvalidJobExitException`) wystarczy wyprowadzić z właściwej
> klasy – nie trzeba nigdzie dopisywać „ten wyjątek to 400”. Nie da się też zapomnieć o obsłudze.
>
> **Dlaczego 500 bez szczegółów?** Szczegóły błędu programu (ścieżki, zapytania SQL) mogłyby pomóc
> atakującemu. Użytkownik dostaje ogólny komunikat i `traceId`, a programista – pełny opis w logu.

### Po stronie frontendu

Jeden `errorInterceptor` czyta `errorCode` i pokazuje komunikat **po polsku** (mapa w `error-messages.ts`, np.
`EmailAlreadyInUse` → „Konto z tym adresem e-mail już istnieje.”). Gdy kodu nie ma na mapie – komunikat ogólny dla danego
kodu HTTP. Ekrany nie muszą parsować błędów; najwyżej zatrzymują kręciołek.
