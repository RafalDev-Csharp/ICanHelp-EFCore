# Dokumentacja ICanHelp

Tu jest dokumentacja aplikacji ICanHelp, pisana tak, żeby dało się ją czytać od początku do końca jak książkę.
Są w niej dwa poziomy:

| Poziom | Folder | Dla kogo | Status |
|---|---|---|---|
| **Ogólna** | [`ogolna/`](ogolna/README.md) | Każdy, kto chce zrozumieć, *co* robi aplikacja, *jak* działa i *dlaczego* jest zbudowana właśnie tak. Bez wchodzenia w każdą klasę. | gotowa |
| **Szczegółowa** | `szczegolowa/` | Programista, który zmienia konkretny obszar (oferty, powiadomienia, alerty, frontend…). | w przygotowaniu |

Ogólna dokumentacja ma też wersję PDF: [`ogolna/ICanHelp-dokumentacja-ogolna.pdf`](ogolna/ICanHelp-dokumentacja-ogolna.pdf).

## Jak zbudować PDF ponownie

Po zmianie któregokolwiek rozdziału (`ogolna/NN-*.md`) albo diagramu (`ogolna/diagramy/*.svg`):

```bash
dokumentacja\zbuduj-pdf.cmd
```

Skrypt (`narzedzia/build-pdf.mjs`) skleja rozdziały w kolejności numerów, wkleja diagramy i drukuje całość do PDF
przeglądarką Chromium z Playwrighta (tego samego, którego używają testy e2e frontendu – nic nie trzeba doinstalowywać,
wystarczy wcześniej `npm ci` w `ICanHelp.Web`).

## Jak ta dokumentacja ma się do plików w `docs/`

Pliki w `docs/` (`ARCHITEKTURA.md`, `HISTORIA-KROKOW.md`, plany kroków) to **notatki robocze** z budowy aplikacji –
krótkie, gęste, pisane dla siebie i dla asystenta AI. Ta dokumentacja opisuje ten sam system, ale **objaśnia**:
zaczyna od pomysłu, prowadzi przez architekturę i pokazuje na przykładach, co się dzieje po kliknięciu przycisku.
