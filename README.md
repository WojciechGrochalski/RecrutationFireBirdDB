RecrutationFireBirdDB 

Apkiacja uruchamia sie według podaje instrukcji w skryptach z poziomu konsoli. 
// Przykładowe wywołania: 
// DbMetaTool build-db --db-dir "C:\db\fb5" --scripts-dir "C:\scripts"
// DbMetaTool export-scripts --connection-string "..." --output-dir "C:\out" 
// DbMetaTool update-db --connection-string "..." --scripts-dir "C:\scripts" 

Przetestowany został scenariusz z tworzeniem bazy danych jednak pozostałem nie dałem rady uruchomić z poziomu konsoli mimo kilkunastu prób z powodu błędu z szyfrowaniem połączenia. 
Z poziomu samej aplikacji wszystkie 3 scenariusze wydają się działać. Jedyny problem jest z wczytaniem procedur z wygenerowanego kodu SQL na podstawie danych zawartych w bazie. 
Pod koniec zorientowałem się ze w instrukcji nie ma jasno napisane czy skrypt powinien aktualizować bazę danych na podstawie metadanych wyciągniętych za pomocą innej komendy. Kod w aplikacji powinien zostać porządnie zrefaktoryzowany ale zbyt dużo czasu zajęła mi konfiguracja FireBirdDB.
Aplikacja działa na zasadzie parsowania komend SQL na pojedyncze wiersze oddzielone średnikiem i wysyłane do bazy danych pojedynczo z uwagi na ograniczenie biblioteki i samej bazy danych.
