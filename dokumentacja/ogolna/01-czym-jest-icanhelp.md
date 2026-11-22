# 1. Czym jest ICanHelp

## Problem, który rozwiązuje

Drobne sprawy domowe – cieknący kran, gniazdko do wymiany, trawnik do skoszenia, szafa do złożenia – są za małe,
żeby szukać firmy, a za trudne (albo zbyt uciążliwe), żeby zrobić je samemu. Jednocześnie obok mieszka albo przejeżdża
ktoś, kto zrobiłby to w pół godziny i chętnie dorobi.

ICanHelp łączy te dwie osoby. Najważniejsze słowo to **„w pobliżu”**: aplikacja pokazuje ogłoszenia na mapie,
pozwala szukać „blisko mnie” i powiadamia pomocnika, gdy coś pojawi się w jego okolicy albo na trasie, którą
codziennie jeździ.

## Dwie role – ale jedno konto

| Rola | Kto to | Co robi |
|---|---|---|
| **Zleceniodawca** (w kodzie `Client`) | osoba z problemem | publikuje ogłoszenie, przyjmuje jedną z ofert, potwierdza wykonanie, ocenia pomocnika |
| **Pomocnik** (w kodzie `Helper`) | osoba, która umie pomóc | szuka ogłoszeń, pyta, składa ofertę z ceną, wykonuje zlecenie, ocenia zleceniodawcę |

Ważne: **rola nie jest cechą konta, tylko roli w danej transakcji.** To samo konto może dziś zlecać skoszenie trawy,
a jutro pomagać sąsiadowi z kranem. Dlatego w aplikacji nie wybiera się „jestem pomocnikiem” przy rejestracji –
zakładka „Zlecenia” ma po prostu dwie części: **Zlecam** i **Pomagam**.

> **Dlaczego tak?** Gdyby rola była przypisana do konta, ludzie musieliby mieć dwa konta albo przełączać tryby.
> W sąsiedzkiej pomocy granica jest płynna – ten, kto dziś pomaga, jutro sam potrzebuje pomocy. Rola liczona
> „w tej transakcji” (właściciel ogłoszenia = zleceniodawca, autor oferty = pomocnik) jest prostsza dla ludzi i dla kodu.

## Jedna historia od początku do końca

Najprościej zrozumieć aplikację na przykładzie. W danych testowych są dwie osoby: **Anna** (zleceniodawczyni z Łodzi)
i **Marek** (pomocnik – hydraulik, złota rączka). Ich konta można wypróbować w oknie „Jak to działa?” w aplikacji.

1. **Ogłoszenie.** Anna dodaje ogłoszenie „Cieknie kran w kuchni”: kategoria *Hydraulika*, opis, budżet 100 zł,
   miejsce na mapie, do 5 zdjęć. Ogłoszenie ma status **Otwarte** (`Open`).
2. **Powiadomienie o okolicy.** Marek ma ustawiony *alert*: „Hydraulika w promieniu 5 km od domu”. Dostaje
   powiadomienie, że w pobliżu pojawiło się nowe ogłoszenie.
3. **Pytanie.** Marek nie jest pewien, czy to bateria, czy uszczelka – pisze pytanie. Powstaje **wątek rozmowy**
   tylko dla Anny i Marka (inni pomocnicy go nie widzą).
4. **Oferta.** Marek składa **ofertę**: 120 zł, jutro między 17:00 a 19:00, z krótką wiadomością.
5. **Negocjacja.** Anna uważa, że 120 zł to za dużo – składa **kontrofertę**: 100 zł. Marek się zgadza i ją przyjmuje
   (albo kontruje dalej). Oferty mogą chodzić w tę i z powrotem.
6. **Przyjęcie.** Gdy jedna strona przyjmie ofertę drugiej, ogłoszenie przechodzi w status **Przyjęte** (`Accepted`).
   Inne oczekujące oferty innych pomocników zostają automatycznie odrzucone. Dopiero teraz strony widzą swoje
   **dane kontaktowe** (telefon, e-mail).
7. **Realizacja.** Marek przyjeżdża i klika **Rozpocznij** (`InProgress`), a po pracy **Zgłoś wykonanie**.
   Anna klika **Potwierdź wykonanie** – ogłoszenie jest **Zakończone** (`Completed`).
8. **Oceny.** Każda ze stron może raz ocenić drugą (1–5 gwiazdek i komentarz). Oceny budują publiczny profil:
   statystyki „Pomagam” i „Zlecam”.

Po drodze w każdym ważnym momencie druga strona dostaje **powiadomienie**: w aplikacji (dzwonek), na żywo
(jeśli ma ją otwartą) i jako **push** na telefon (jeśli się zgodziła).

## Co jeszcze może się zdarzyć

Życie nie zawsze idzie prostą drogą, więc aplikacja ma też ścieżki boczne:

- **Anulowanie** – zleceniodawca może zdjąć ogłoszenie, dopóki praca się nie zaczęła.
- **Zmiana ogłoszenia** – zleceniodawca może poprawić treść, dopóki ogłoszenie jest otwarte. Oferty złożone przed
  zmianą stają się *nieaktualne* – autor widzi, co się zmieniło, i może je podtrzymać, zmienić albo wycofać.
- **Rezygnacja** – po przyjęciu oferty, a przed rozpoczęciem pracy, każda strona może zrezygnować (z podaniem
  powodu). Ogłoszenie wraca do statusu Otwarte i może dostać nowe oferty.
- **Przerwanie** – gdy praca już trwa, każda strona może ją przerwać (z powodem). To stan końcowy; druga strona
  może raz dopisać swoje stanowisko. Przerwane zlecenia są widoczne na publicznym profilu.

## Reputacja, której nie da się łatwo „nabić”

Oceny są w takiej aplikacji walutą zaufania, więc ktoś mógłby próbować je sztucznie podbijać (np. umawiając się
z kolegą na fikcyjne zlecenia). Dlatego średnia na profilu liczy się ostrożnie:

- **jeden głos na osobę** – dziesięć ocen od tej samej osoby liczy się jak jedna (ich średnia),
- zlecenia potwierdzone szybciej niż 30 minut po przyjęciu **nie wchodzą do średniej**,
- kolejne zlecenia z tym samym partnerem w ciągu 7 dni **nie wchodzą do średniej**.

Na profilu widać więc np. „12 ocen od 9 osób”.

## Najważniejsze funkcje w skrócie

| Obszar | Co użytkownik może zrobić |
|---|---|
| Szukanie | lista i mapa ogłoszeń, fraza, kategorie, „Blisko mnie” (do 200 km), ulubione |
| Ogłoszenia | dodać, zmienić, anulować, wystawić ponownie; do 5 zdjęć |
| Negocjacje | pytania w wątku, oferta, kontroferta, zmiana własnej oferty, przyjęcie, odrzucenie, wycofanie |
| Realizacja | rozpocznij, zgłoś wykonanie, potwierdź; rezygnacja i przerwanie z powodem |
| Oceny i profil | wzajemne oceny, publiczny profil ze statystykami, lista „do wystawienia” |
| Powiadomienia | dzwonek z listą, na żywo w otwartej aplikacji, push na telefon |
| Alerty | „powiadom mnie o nowych ogłoszeniach”: w obszarze, wzdłuż trasy albo w całej Polsce |
| Konto | rejestracja, logowanie, motyw jasny / ciemny, instalacja aplikacji na telefonie |

W aplikacji odpowiada temu pięć zakładek na dole ekranu: **Szukaj · Ulubione · Dodaj · Zlecenia · Konto**,
plus dzwonek powiadomień w nagłówku.
