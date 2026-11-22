# 0. Wstęp

## Dla kogo jest ten dokument

Dla każdego, kto chce zrozumieć aplikację ICanHelp **od podstaw**: co robi, z jakich części się składa, co dzieje się
po kliknięciu przycisku i – co najważniejsze – **dlaczego** jest zbudowana tak, a nie inaczej.

Nie trzeba znać całego kodu. Przyda się ogólne pojęcie, czym jest aplikacja internetowa (przeglądarka wysyła
żądanie do serwera, serwer odpowiada), ale każde ważniejsze pojęcie jest wyjaśnione w tekście albo
w [słowniczku](13-slowniczek.md).

## Czego tu nie ma

To jest dokumentacja **ogólna**. Pokazuje mapę i główne drogi, ale nie każdą uliczkę. Nie znajdziesz tu:

- listy wszystkich endpointów i pól w odpowiedziach,
- każdej reguły biznesowej (np. co dokładnie dzieje się z ofertą, gdy ogłoszenie zostanie zmienione),
- szczegółów konfiguracji każdego serwisu.

To będzie w dokumentacji **szczegółowej** (folder `dokumentacja/szczegolowa/`). Do czasu jej powstania szczegóły
są w notatkach roboczych: `docs/ARCHITEKTURA.md` i w komentarzach w kodzie.

## Jak czytać

Rozdziały są ułożone tak, żeby każdy budował na poprzednim:

1. **Rozdziały 1–2** – *co* to jest i *z czego* się składa. Bez kodu.
2. **Rozdziały 3–4** – *jak* jest poukładany backend i *jakie reguły* pilnują porządku.
3. **Rozdziały 5–8** – *co się dzieje*, gdy ktoś klika: zapis, odczyt, powiadomienia, logowanie, błędy.
   To serce dokumentu – po nich rozumiesz, jak płynie request.
4. **Rozdziały 9–12** – frontend, baza, testy, uruchamianie i wdrożenie.

W tekście co jakiś czas pojawia się ramka:

> **Dlaczego tak?** W takiej ramce jest uzasadnienie decyzji – jaki problem rozwiązuje i co byłoby gorsze w innym
> podejściu. Jeśli chcesz tylko wiedzieć *jak* działa aplikacja, możesz je pominąć. Jeśli chcesz zrozumieć, *po co*
> tak jest – to najważniejsze fragmenty.

Nazwy z kodu (klasy, pliki, adresy) są zapisane `taką czcionką`. Nazwy w kodzie są po angielsku, opisy po polsku –
tak samo jak w samym projekcie.

## Aplikacja w jednym zdaniu

**ICanHelp to tablica ogłoszeń drobnej pomocy sąsiedzkiej: ktoś ma problem (cieknący kran), ktoś inny umie go
rozwiązać i akurat jest w pobliżu – składa ofertę, strony się dogadują, zlecenie zostaje wykonane i obie strony
wystawiają sobie oceny.**

Działa jako aplikacja w przeglądarce, którą można zainstalować na telefonie jak zwykłą aplikację (PWA), z mapą,
czatem negocjacyjnym i powiadomieniami. Pokazowa wersja jest na https://icanhelp-u.azurewebsites.net.
