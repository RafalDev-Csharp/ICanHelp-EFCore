# ICanHelp – dokumentacja ogólna

Wersja do druku: [ICanHelp-dokumentacja-ogolna.pdf](ICanHelp-dokumentacja-ogolna.pdf).

## Spis rozdziałów

| Nr | Rozdział | O czym |
|---|---|---|
| 0 | [Wstęp](00-wstep.md) | dla kogo jest ta dokumentacja i jak ją czytać |
| 1 | [Czym jest ICanHelp](01-czym-jest-icanhelp.md) | pomysł, role, jedna historia od ogłoszenia do oceny |
| 2 | [Wielki obraz](02-wielki-obraz.md) | z jakich części składa się system i gdzie działa |
| 3 | [Warstwy backendu](03-warstwy-backendu.md) | Core, Application, Infrastructure, Api – i dlaczego cztery |
| 4 | [Model domeny](04-model-domeny.md) | ogłoszenie, oferta, rozmowa, ocena; statusy i reguły |
| 5 | [Droga requestu: zapis](05-droga-requestu-zapis.md) | „Złóż ofertę” krok po kroku – od kliknięcia do bazy |
| 6 | [Droga requestu: odczyt](06-droga-requestu-odczyt.md) | jak aplikacja czyta dane i dlaczego inaczej niż zapisuje |
| 7 | [Zdarzenia i powiadomienia](07-zdarzenia-i-powiadomienia.md) | co dzieje się w tle: outbox, SignalR, push |
| 8 | [Logowanie, prywatność, błędy](08-logowanie-prywatnosc-bledy.md) | tokeny JWT, kto co widzi, jak wracają błędy |
| 9 | [Frontend](09-frontend.md) | aplikacja w przeglądarce i na telefonie (Angular + Ionic, PWA) |
| 10 | [Baza danych](10-baza-danych.md) | SQL Server, EF Core, migracje, wyszukiwanie po odległości |
| 11 | [Testy i jakość](11-testy-i-jakosc.md) | jakie są testy, `verify.cmd`, CI |
| 12 | [Uruchamianie i wdrożenie](12-uruchamianie-i-wdrozenie.md) | jak odpalić lokalnie, jak trafia na Azure |
| 13 | [Słowniczek](13-slowniczek.md) | pojęcia, które pojawiają się w tekście |

Diagramy są w [`diagramy/`](diagramy/) (pliki SVG – można je otworzyć w przeglądarce).
