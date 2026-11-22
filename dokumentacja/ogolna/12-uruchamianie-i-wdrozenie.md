# 12. Uruchamianie i wdrożenie

## Czego potrzeba na komputerze

- **.NET 9 SDK** – backend,
- **Docker** – lokalny SQL Server i testy integracyjne,
- **Node.js** (22 LTS lub nowszy) – frontend,
- Windows – skrypty `.cmd` i `.ps1` są pisane pod Windows (PowerShell).

## Trzy sposoby uruchomienia lokalnie

### 1. Na co dzień – programowanie

Dwa okna terminala:

```bash
docker compose up -d                 # SQL Server w Dockerze (localhost:1433)
dotnet run --project ICanHelp.Api    # API: http://localhost:5080 (Swagger: /swagger)
```

```bash
cd ICanHelp.Web
npm ci                               # pierwszy raz albo po zmianie zależności
npm start                            # aplikacja: http://localhost:4200 (zmiany widać od razu)
```

Swagger (http://localhost:5080/swagger) to strona, na której można klikać w każdy endpoint API i wysyłać żądania
bez frontendu. Gotowe przykłady całego przepływu są też w pliku `ICanHelp.Api/ICanHelp.Api.http`.

### 2. „Jak na produkcji” – z PWA i pushami

```bash
serve-local.cmd
```

Buduje frontend, kopiuje go do `ICanHelp.Api/wwwroot` i uruchamia API na **https://localhost:7080**. Teraz to API
serwuje aplikację – dokładnie tak jak w chmurze. Tylko w tym trybie działa service worker, instalacja aplikacji
i push (wymagają HTTPS i zbudowanej aplikacji).

### 3. Na telefonie

```bash
start-all.cmd
```

To samo co wyżej, a do tego **tunel cloudflared** – publiczny adres HTTPS, który prowadzi do Twojego komputera.
Ten adres otwiera się na telefonie i można testować aplikację „w ręku”, z pushami. Ctrl+C zatrzymuje wszystko.

## Konfiguracja i sekrety

Ustawienia backendu są w `appsettings.json` (wspólne) i `appsettings.Development.json` (tylko lokalnie). Najważniejsze:

| Ustawienie | Po co | Skąd na serwerze |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | adres bazy | zmienna środowiskowa |
| `Auth:SigningKey` | tajny klucz do podpisywania tokenów (min. 32 bajty) | zmienna środowiskowa – bez niej API **nie wystartuje** poza Development |
| `Push:Fcm:CredentialsPath` / `…Json` | klucz konta Firebase do wysyłania pushy | zmienna środowiskowa / plik poza repo |
| `Outbox:Interval` | jak często działa outbox (2 s) | appsettings |
| `Alerts:DailyLimit`, `Alerts:QuietHours…` | limit powiadomień z alertów, cisza nocna | appsettings |

**Żaden prawdziwy sekret nie jest w repozytorium.** Lokalnie wystarcza klucz deweloperski z
`appsettings.Development.json`, a klucz Firebase leży w `dotnet user-secrets` (poza folderem projektu). Skrypt
wdrożenia sam generuje hasło bazy i klucz JWT i zapisuje je w `%USERPROFILE%\.icanhelp\`. Na serwerze ustawienia z dwukropkiem zapisuje się z podwójnym
podkreśleniem: `Auth__SigningKey`.

## Wdrożenie na Azure

Pokazowa wersja działa pod adresem **https://icanhelp-u.azurewebsites.net**. Wdraża ją jeden skrypt:

```bash
.\scripts\deploy-azure.ps1 -Create    # pierwszy raz: zakłada zasoby w Azure i wdraża
.\scripts\deploy-azure.ps1            # kolejne wdrożenia: build + publikacja + wysyłka
```

Co zakłada skrypt:

| Zasób Azure | Rola |
|---|---|
| **App Service** (Linux) | serwer, na którym działa API (a ono serwuje frontend) – HTTPS daje Azure |
| **Azure SQL Database** | baza danych |
| grupa zasobów + polityka | porządek i blokada przypadkowego założenia drogich zasobów |

Wdrożenie wygląda tak: skrypt buduje frontend → wkłada go do `wwwroot` API → publikuje API (`dotnet publish`) →
pakuje i wysyła na App Service. Przy starcie nowej wersji API samo wykonuje migracje bazy ([rozdział 10](10-baza-danych.md)).

> **Dlaczego Azure App Service + Azure SQL?** To naturalne środowisko dla .NET i SQL Servera: nic nie trzeba
> przepisywać, HTTPS i domena są w zestawie, a mała aplikacja mieści się w darmowych albo bardzo tanich planach.

### Plany i koszty (stan na 22.11.2026)

- Teraz: plan **B1** z opcją *Always On* (aplikacja nie zasypia) i baza **S1** – opłacane z kredytu próbnego Azure
  (do 20.12.2026; limit wydatków włączony, więc nic nie obciąży karty).
- Przed końcem kredytu: powrót na darmowe plany poleceniem `deploy-azure.ps1 -Sku F1`. Darmowa aplikacja usypia
  się przy braku ruchu, a darmowa baza się pauzuje – pierwsze wejście po przerwie trwa wtedy dłużej. Przy tej
  zmianie powstaje nowa darmowa baza z danymi pokazowymi (płatnej bazy nie da się zamienić na darmową).

## Co dalej (plan)

- testy na telefonach (Android, iPhone) i test z prawdziwymi użytkownikami,
- „jestem w okolicy” na żądanie – pomocnik zgłasza, gdzie teraz jest, i widzi ogłoszenia po drodze,
- aplikacje w sklepach (Capacitor – ten sam kod opakowany jako aplikacja Android / iOS).
