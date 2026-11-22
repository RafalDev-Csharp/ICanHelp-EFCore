# 3. Warstwy backendu

Backend to nie jeden duży projekt, tylko **cztery** – każdy z inną odpowiedzialnością. Taki układ nazywa się
**Clean Architecture** (czysta architektura). Brzmi poważnie, ale idea jest prosta.

## Analogia: restauracja

- **Core** – *przepisy i zasady kuchni*: co to jest danie, z czego się składa, czego nie wolno (np. „nie podajemy
  surowego kurczaka”). Przepisy nie wiedzą, w jakiej kuchni się gotuje ani kto zamawia.
- **Application** – *kucharz realizujący zamówienie*: „zamówienie nr 12: zupa” → bierze składniki, robi według
  przepisu, wydaje. Wie, *co* trzeba zrobić, ale nie zajmuje się tym, skąd są składniki.
- **Infrastructure** – *zaplecze*: lodówka, magazyn, dostawcy, telefon. Tu są konkretne urządzenia i technika.
- **Api** – *kelner i sala*: przyjmuje zamówienie od gościa, przekazuje kuchni, przynosi wynik albo informację
  „niestety, tego dziś nie ma”.

Kelner może się zmienić, lodówka może zostać wymieniona na nowszą – a przepisy zostają te same.

![Cztery warstwy backendu i kierunek zależności](diagramy/02-warstwy.svg)

## Cztery projekty

| Projekt | Co w nim jest | Od czego zależy |
|---|---|---|
| `ICanHelp.Core` | **domena**: encje (`Announcement`, `Offer`, `User`…), obiekty wartości (`Price`, `Location`…), statusy, reguły biznesowe, zdarzenia, wyjątki, *interfejsy* repozytoriów | **od niczego** – czysty C# |
| `ICanHelp.Application` | **przypadki użycia**: komendy („złóż ofertę”) i ich handlery, definicje zapytań, DTO (kształt odpowiedzi), logika powiadomień, interfejsy usług (zegar, pliki, push) | Core |
| `ICanHelp.Infrastructure` | **technika**: Entity Framework i SQL Server, repozytoria, handlery zapytań, JWT i hasła, outbox, push przez Firebase, zapis plików | Application, Core |
| `ICanHelp.Api` | **wejście z sieci**: kontrolery HTTP, SignalR, zamiana błędów na odpowiedzi, Swagger, serwowanie frontendu, `Program.cs` (składa wszystko w całość) | wszystkie powyższe |

**Najważniejsza zasada: zależności wskazują do środka.** Core nie wie, że istnieje baza danych ani internet.
Application nie wie, że baza to SQL Server. Dopiero Infrastructure i Api znają konkretne technologie.

## Jak środek korzysta z zewnątrz, nie znając go?

Przez **interfejsy**. Przykład: handler w Application musi wczytać ogłoszenie z bazy. Nie może zależeć od
Infrastructure (to byłaby strzałka „na zewnątrz”), więc:

1. Core definiuje **interfejs** – „umowę”: `IAnnouncementRepository` z metodą „daj ogłoszenie o tym id”.
2. Application używa tylko tej umowy.
3. Infrastructure **realizuje** umowę klasą, która naprawdę pyta SQL Server.
4. Przy starcie programu `Program.cs` mówi kontenerowi zależności (DI): „kiedy ktoś prosi o
   `IAnnouncementRepository`, daj mu tę klasę z Infrastructure”.

Tak samo działa zegar (`IClock` – „która jest godzina”), zapis plików (`IFileStorage`), wysyłka pushy (`IPushSender`)
i transakcja (`IUnitOfWork`).

> **Dlaczego tak?**
> - **Reguły w jednym miejscu.** Wszystko, co mówi „wolno / nie wolno”, jest w Core. Nie trzeba szukać reguł
>   rozsianych po kontrolerach, zapytaniach SQL i ekranach.
> - **Łatwe testy.** Reguły domeny testuje się bez bazy, serwera i sieci – w milisekundach. Handlery testuje się
>   z ręcznie napisanymi „udawanymi” repozytoriami (fake'ami). Dlatego testów jest kilkaset i schodzą szybko.
> - **Wymienialność.** Gdyby push miał iść przez inną usługę albo zdjęcia do chmury zamiast na dysk – zmienia się
>   jedna klasa w Infrastructure. Core i Application zostają bez zmian. Tak już było: wysyłka pushy ma dwie wersje
>   (Firebase albo tylko zapis do logu – gdy nie ma klucza) i reszta kodu o tym nie wie.

## Kto rejestruje co (DI)

Każda warstwa ma metodę rozszerzającą, którą woła `Program.cs`:

```csharp
// Application:    handlery komend, handlery zdarzeń, powiadomienia
// Infrastructure: baza, repozytoria, handlery zapytań, JWT, outbox, push
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);
```

Handlerów nie trzeba dopisywać ręcznie – biblioteka **Scrutor** przegląda projekt i sama rejestruje każdą klasę,
która implementuje `ICommandHandler<>`, `IQueryHandler<,>` albo `IDomainEventHandler<>`. Nowy handler = nowa klasa,
nic więcej.

## Komendy i zapytania (CQRS w wersji „light”)

Wszystko, co robi backend, to albo **komenda** (zmienia stan: „złóż ofertę”, „przyjmij ofertę”), albo **zapytanie**
(tylko czyta: „pokaż ogłoszenie”, „moje powiadomienia”). Te dwa rodzaje są celowo obsługiwane różnie:

| | Komenda | Zapytanie |
|---|---|---|
| Przykład | `MakeOffer`, `AcceptOffer`, `SignUp` | `GetAnnouncementById`, `GetMyConversations` |
| Definicja | Application | Application |
| Handler | **Application** (`Commands/Handlers`) | **Infrastructure** (`DAL/Handlers`) |
| Jak działa | wczytuje cały agregat przez repozytorium → woła metodę domeny (reguły!) → zapisuje w transakcji | czyta prosto z bazy tylko potrzebne kolumny i od razu buduje odpowiedź (DTO) |
| Co zwraca | zwykle nic (albo id nowego obiektu) | dane |

To podejście nazywa się **CQRS** (Command Query Responsibility Segregation – rozdzielenie zapisu od odczytu).
Szczegóły i uzasadnienie – w rozdziałach [5](05-droga-requestu-zapis.md) i [6](06-droga-requestu-odczyt.md).

Nie ma tu „mediatora” (popularnej biblioteki MediatR). Kontroler dostaje handler wprost i go woła – mniej magii,
łatwiej przejść w kodzie od kontrolera do handlera („Go to definition”).

## Zasady, których kod trzyma się wszędzie

Kilka reguł, które warto znać, czytając dowolny plik backendu:

1. **Encje pilnują same siebie.** Pola mają `private set` – nie da się z zewnątrz ustawić `Status = Completed`.
   Zmiana stanu tylko przez metodę z regułami: `announcement.AcceptOffer(...)`.
2. **Obiekty wartości sprawdzają się przy tworzeniu.** `Price` z ujemną kwotą po prostu nie powstanie – konstruktor
   rzuci wyjątek. Dalej w kodzie każda `Price` jest już poprawna.
3. **Domena nie pyta o godzinę.** Czas przychodzi parametrem (`AddOffer(..., createdAtUtc)`), a w Application daje
   go `IClock`. Dzięki temu w testach można „zatrzymać zegar”. Wszystkie daty są w UTC.
4. **Status zamiast wielu przełączników.** Ogłoszenie ma jeden `Status` (Open, Accepted…) zamiast pól `IsAccepted`,
   `IsStarted`, `IsDone`, które mogłyby się wzajemnie wykluczać.
5. **Rodzaj błędu = klasa wyjątku.** Złamana reguła → `DomainRuleException`, czegoś nie ma → `…NotFoundException`,
   złe dane → `Invalid…Exception`. Na tej podstawie API samo wybiera kod odpowiedzi ([rozdział 8](08-logowanie-prywatnosc-bledy.md)).
6. **Repozytoria nie zapisują.** Zapis i transakcja to zadanie `IUnitOfWork` – jedna zmiana, jedna transakcja.
7. **Wszystko asynchronicznie.** Każda operacja na bazie czy sieci jest `async` i przyjmuje `CancellationToken`
   (gdy użytkownik zamknie stronę, serwer może przerwać pracę).
