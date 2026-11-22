# 11. Testy i jakość

Aplikacja ma kilkaset testów automatycznych. Ich zadanie jest proste: po każdej zmianie w kilka minut sprawdzić,
że nic, co działało, się nie zepsuło. Stan z 22.11.2026: **ponad 600 testów backendu** i **ponad 450 testów
frontendu**, wszystkie zielone.

## Piramida testów

| Projekt / rodzaj | Co sprawdza | Czego potrzebuje | Szybkość |
|---|---|---|---|
| `ICanHelp.Core.Tests` | **reguły domeny**: czy można złożyć ofertę, przejścia statusów, kto co widzi, reputacja | nic – czysty C# | milisekundy |
| `ICanHelp.Application.Tests` | **handlery**: czy komenda woła właściwe rzeczy, kto dostaje powiadomienie | ręcznie napisane „udawane” repozytoria (`Fakes/`) | milisekundy |
| `ICanHelp.Api.Tests` (integracyjne) | **całe API przez HTTP**: logowanie, prywatność, pełne negocjacje, outbox, szukanie po odległości, serwowanie frontendu | prawdziwy SQL Server w Dockerze (Testcontainers) | sekundy |
| Frontend – Vitest | serwisy, reguły ekranów (jakie przyciski przy ofercie), komponenty, interceptory | przeglądarka udawana w pamięci (jsdom) | sekundy |
| Frontend – Playwright (e2e) | kilka scenariuszy „przeklikania” prawdziwej aplikacji w Chromium (ekran telefonu Pixel 7) | uruchomiona aplikacja i przeglądarka Chromium | dziesiątki sekund |

Biblioteki: **xUnit** + **Shouldly** (czytelne asercje: `offer.Status.ShouldBe(OfferStatus.Accepted)`) po stronie
.NET; **Vitest** i **Playwright** po stronie frontu.

> **Dlaczego tyle testów domeny, a mniej integracyjnych?** Reguły biznesowe są najważniejsze i najczęściej się
> zmieniają, a testy domeny są natychmiastowe – można ich mieć setki. Testy integracyjne są wolniejsze, ale
> sprawdzają to, czego testy jednostkowe nie złapią: czy SQL naprawdę działa, czy prywatność jest pilnowana na
> poziomie HTTP, czy wszystkie warstwy dobrze się ze sobą łączą. To właśnie ta „piramida”: dużo szybkich na dole,
> mniej wolnych na górze. Dobry podział jest możliwy dzięki warstwom z [rozdziału 3](03-warstwy-backendu.md).

## Jak działają testy integracyjne

- Na początku przebiegu **Testcontainers** uruchamia w Dockerze świeży SQL Server, a `WebApplicationFactory`
  uruchamia całe API w pamięci (bez prawdziwej sieci).
- Testy wysyłają prawdziwe żądania HTTP: rejestrują użytkowników, logują się, składają oferty, sprawdzają kody
  odpowiedzi i treść.
- Outbox w testach nie działa sam co 2 sekundy – test woła go ręcznie (`ProcessOutboxAsync()`), żeby wiedzieć,
  kiedy powiadomienia są gotowe.
- Push nie idzie do Firebase – zamiast tego `RecordingPushSender` zapisuje, co *zostałoby* wysłane.
- Baza nie jest czyszczona między testami: każdy test zakłada własnych użytkowników i patrzy tylko na swoje dane.
  Dzięki temu testy sobie nie przeszkadzają, a jeden kontener z bazą wystarcza na cały przebieg.

## `verify.cmd` – jeden przycisk „sprawdź wszystko”

Po każdym kroku pracy uruchamia się jedno polecenie:

```bash
verify.cmd
```

Ono po kolei:

1. buduje backend (`dotnet build`),
2. uruchamia testy jednostkowe (Core, Application),
3. uruchamia testy integracyjne (jeśli działa Docker),
4. podnosi API i **przegenerowuje klienta API dla frontu** (`npm run api`) – jeśli backend zmienił kształt danych,
   frontend od razu to zobaczy,
5. na froncie: `npm ci`, **lint** (styl i typowe błędy), testy, **build** produkcyjny.

Wynik ląduje w `.verify/report.md` (z logami każdego kroku w `.verify/*.log`). Na końcu raportu jest „WSZYSTKO OK”
albo lista tego, co trzeba poprawić. Przełączniki: `-Quick` (bez Dockera), `-SkipBackend`, `-SkipFrontend`.

## CI – sprawdzanie na GitHubie

Plik `.github/workflows/ci.yml` uruchamia na GitHub Actions przy każdym pushu i pull requeście dwa zadania:

- **backend:** build, testy jednostkowe, testy integracyjne (z Dockerem na maszynie GitHuba),
- **frontend:** `npm ci`, lint, testy, build.

Zielony znaczek CI w README oznacza, że ostatnia wersja przechodzi wszystko.

## Inne zabezpieczenia jakości

- **Typy wszędzie:** C# z włączonym `Nullable` (kompilator ostrzega przed `null`), TypeScript w trybie `strict`.
- **Lint i formatowanie** (ESLint + Prettier) na froncie – jednolity styl, kolejność importów, jawne typy.
- **Reguły w jednym miejscu** – mniej miejsc, w których można się pomylić (rozdziały 3–4).
