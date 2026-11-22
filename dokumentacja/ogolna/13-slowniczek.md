# 13. Słowniczek

Pojęcia, które pojawiają się w tej dokumentacji, w kolejności alfabetycznej.

| Pojęcie | Wyjaśnienie |
|---|---|
| **Access token** | krótko ważny (1 h) „bilet” dołączany do każdego żądania; dowód, kim jest użytkownik. Zobacz *JWT*. |
| **Agregat** | grupa obiektów domeny zmienianych razem, z jednym „szefem” (korzeniem), który pilnuje reguł całości – np. ogłoszenie z ofertami i zdjęciami. |
| **Alert** | zapisane życzenie „powiadom mnie o nowych ogłoszeniach” – w obszarze, wzdłuż trasy albo w całym kraju. |
| **API** | „okienko” serwera dla programów: zestaw adresów (`/api/...`), pod które frontend wysyła żądania i dostaje dane w JSON. |
| **ASP.NET Core** | framework .NET do budowy serwerów WWW i API. |
| **Azure** | chmura Microsoftu; tu działa pokazowa wersja (App Service + Azure SQL). |
| **Backend** | część działająca na serwerze: reguły, baza, powiadomienia. |
| **Clean Architecture** | podział kodu na warstwy, w którym zależności wskazują do środka, a reguły biznesowe nie zależą od techniki. |
| **CQRS** | rozdzielenie zapisu (komendy) od odczytu (zapytania) – każdy obsługiwany w sposób najlepszy dla siebie. |
| **DI (wstrzykiwanie zależności)** | klasa nie tworzy sama swoich pomocników, tylko dostaje je w konstruktorze; kto dokładnie, decyduje rejestracja przy starcie programu. |
| **Docker** | narzędzie do uruchamiania programów (np. SQL Server) w odizolowanych „kontenerach”, bez instalowania ich w systemie. |
| **Domena** | świat, którym zajmuje się aplikacja (ogłoszenia, oferty, zlecenia) wraz z jego regułami. |
| **DTO** | obiekt opisujący kształt danych wysyłanych przez API – osobny od encji z bazy. |
| **EF Core (Entity Framework)** | biblioteka tłumacząca obiekty C# na tabele i zapytania SQL. |
| **Encja** | obiekt domeny z własną tożsamością (id), np. ogłoszenie, użytkownik. |
| **Endpoint** | jeden adres API z metodą HTTP, np. `POST /api/announcements/{id}/offers`. |
| **FCM (Firebase Cloud Messaging)** | usługa Google dostarczająca pushe na telefony i do przeglądarek. |
| **Frontend** | część działająca w przeglądarce użytkownika: ekrany i interakcja. |
| **Handler** | klasa obsługująca jedną komendę, jedno zapytanie albo jedno zdarzenie. |
| **Idempotentność** | właściwość operacji, którą można wykonać dwa razy z tym samym skutkiem co raz – np. ponowne przetworzenie zdarzenia nie tworzy drugiego powiadomienia. |
| **Interceptor** | funkcja we frontendzie, przez którą przechodzi każde żądanie HTTP (dokleja token, obsługuje błędy). |
| **JSON** | tekstowy format danych używany między frontendem a API: `{ "price": 120 }`. |
| **JWT** | JSON Web Token – podpisany przez serwer token z danymi użytkownika; nie da się go podrobić bez tajnego klucza. |
| **Komenda** | żądanie zmiany stanu („złóż ofertę”), obsługiwane przez handler komendy. |
| **Middleware / potok** | kolejne kroki, przez które przechodzi każde żądanie na serwerze (błędy, logowanie, routing…). |
| **Migracja** | plik opisujący zmianę struktury bazy; wykonywane automatycznie przy starcie API. |
| **NSwag** | narzędzie generujące klienta API w TypeScripcie na podstawie opisu Swagger. |
| **Obiekt wartości (VO)** | mały obiekt bez tożsamości, sprawdzający się przy tworzeniu – np. `Price`, `Location`. |
| **Outbox** | „skrzynka nadawcza” w bazie: zdarzenia zapisane razem ze zmianą i wysyłane później w tle; gwarantuje, że żadne nie zginie. |
| **ProblemDetails** | standardowy format JSON dla błędów HTTP (RFC 9457); u nas z dodatkowym `errorCode` i `traceId`. |
| **PWA** | Progressive Web App – strona, którą można zainstalować jak aplikację, działająca też w tle (push). |
| **Refresh token** | długo ważny (30 dni) token służący tylko do zdobycia nowego access tokenu; przy każdym użyciu wymieniany (rotacja). |
| **Repozytorium** | klasa wczytująca i dodająca agregaty jednego typu; interfejs w Core, realizacja w Infrastructure. |
| **Rewizja** | numer wersji ogłoszenia, rośnie przy każdej realnej zmianie; pozwala wykryć nieaktualne oferty i równoczesne edycje. |
| **Service worker** | skrypt przeglądarki działający w tle aplikacji: pamięć podręczna plików i odbiór pushy. |
| **SignalR** | biblioteka do stałego połączenia przeglądarka ↔ serwer; serwer może „wypchnąć” wiadomość natychmiast. |
| **Swagger / OpenAPI** | opis wszystkich endpointów API; strona `/swagger` pozwala je wypróbować. |
| **Testcontainers** | biblioteka uruchamiająca na czas testów prawdziwą bazę w Dockerze. |
| **Transakcja** | grupa zmian w bazie wykonywana „wszystko albo nic”. |
| **Unit of Work** | u nas `IUnitOfWork` – opakowanie jednej zmiany w transakcję + zapis + przeniesienie zdarzeń do outboksa. |
| **Zdarzenie domenowe** | notatka „co się stało” (np. `OfferMade`), którą zapisuje agregat; na jej podstawie powstają powiadomienia. |
