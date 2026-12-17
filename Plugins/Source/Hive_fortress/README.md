# Hive_fortress (wersja eksperymentalna)

Plugin wyznacza i na bieżąco odświeża przybliżoną trasę do ręcznie oznaczonego wyjścia. Nie wymaga zainstalowanego Radara. Projekt używa siatki terenu i projekcji mapy ExileApi, tak jak Radar.

## Instalacja i obsługa

1. Katalog `Hive_fortress` powinien znajdować się w `Plugins/Source/`. Uruchom ExileApi ponownie i włącz plugin w menu F12. Wymagane jest ExileApi zgodne z dołączonymi DLL i .NET 10.
2. Zaraz po wejściu do Hive Fortress stań przy wyjściu i naciśnij **F8**. Od tego momentu trasa jest widoczna na mapie, również w trakcie fal i po ich ukończeniu.
3. Jeśli po rozpoczęciu walki ręka blokuje wyznaczoną trasę, otwórz mapę, wskaż zablokowane przejście kursorem i naciśnij **F9**. Plugin doda okrągłą przeszkodę i przeliczy trasę. Promień można zmienić w ustawieniach przed oznaczeniem kolejnej przeszkody. Czerwone kółko oznacza jej środek, nie pełny promień.
4. **F10** usuwa wyjście, przeszkody i trasę; ponowne F8 zapisuje nowe wyjście i usuwa przeszkody. Zmiana obszaru także czyści dane. Klawisze można zmienić w menu.

**Ograniczenia:** plugin nie wykrywa automatycznie wejścia, końca fal ani rąk. Siatka terenu udostępniana przez ExileApi może nie uwzględniać dynamicznych przeszkód, a punkt zaznaczony F9 i promień są przybliżone. Dlatego trasa nie jest gwarancją przejścia: sprawdzaj ręce na minimapie i oznaczaj zablokowane przejścia. Brak ścieżki oznacza jedynie, że nie znaleziono jej w dostępnych danych, nie że wyjście jest niemożliwe. Plugin nie steruje postacią.

Projekt testowy algorytmu: `dotnet run --project tests/HiveFortress.PathTests` z katalogu głównego repozytorium.
