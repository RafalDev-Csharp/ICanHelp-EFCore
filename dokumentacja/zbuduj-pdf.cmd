@echo off
rem Dokumentacja ogolna -> dokumentacja\ogolna\ICanHelp-dokumentacja-ogolna.pdf
rem Wymaga Node.js i zaleznosci frontendu (npm ci w ICanHelp.Web) - Playwright drukuje PDF.
node "%~dp0narzedzia\build-pdf.mjs" %*
exit /b %ERRORLEVEL%
