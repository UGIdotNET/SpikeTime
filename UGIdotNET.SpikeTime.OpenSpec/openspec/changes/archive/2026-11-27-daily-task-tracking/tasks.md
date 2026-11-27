# Tasks

## 1. Struttura applicativa

- [x] 1.1 Creare la soluzione .NET 11 e la Blazor Web App ASP.NET Core con interattività server; verificare compilazione e avvio della pagina iniziale.
- [x] 1.2 Configurare EF Core con SQLite e una factory di contesti di breve durata, con percorso del database configurabile; verificare la connessione a un database temporaneo.
- [x] 1.3 Creare il progetto di test e collegarlo alla soluzione; verificare che il runner esegua i test.
- [x] 1.4 Prima di implementare la creazione, scrivere un test integrato che crei un task e ne verifichi i dati in una seconda sessione browser e dopo il riavvio del server; verificare che fallisca perché il comportamento non è ancora disponibile.

## 2. Modello e persistenza

- [x] 2.1 Definire il modello del task con identificativo, titolo, descrizione facoltativa e date nullable; creare la migrazione iniziale e verificare che si applichi a un database vuoto.
- [x] 2.2 Prima dell'implementazione, scrivere test eseguibili su SQLite temporaneo per salvataggio e lettura, descrizione facoltativa, date vuote e rifiuto di titoli mancanti o composti solo da spazi; verificare che le asserzioni sui comportamenti non ancora implementati falliscano.
- [x] 2.3 Implementare salvataggio e lettura dei task con validazione server del titolo; verificare che i test del punto 2.2 passino.
- [x] 2.4 Documentare configurazione del percorso, applicazione della migrazione, avvio e backup coerente del database, includendo il rischio di accesso non autenticato; verificare i passaggi di avvio e migrazione su un database nuovo.

## 3. Interfaccia di creazione e consultazione

- [x] 3.1 Prima di realizzare l'interfaccia, scrivere test eseguibili per la creazione con e senza descrizione, la validazione del titolo e la visualizzazione del task senza date né effort; verificare che le asserzioni sui comportamenti non ancora implementati falliscano.
- [x] 3.2 Realizzare il form e l'elenco dei task salvati; verificare che i test del punto 3.1 passino.
- [x] 3.3 Prima di implementare la gestione degli errori, scrivere un test che simuli un errore di persistenza e verifichi il messaggio visibile, l'assenza di conferma e il log sul server; verificare che fallisca prima della gestione.
- [x] 3.4 Gestire l'errore di salvataggio; verificare che il test del punto 3.3 passi.

## 4. Verifica integrata

- [x] 4.1 Eseguire il test integrato del punto 1.4 con database persistente e verificare che passi.

## 5. Migrazioni automatiche all'avvio

- [x] 5.1 Prima dell'implementazione, scrivere un test integrato che avvii l'app con un database SQLite inesistente e verifichi schema e creazione di un task senza migrazione manuale; verificare che fallisca per l'assenza dello schema.
- [x] 5.2 Prima dell'implementazione, scrivere test di avvio per un database già aggiornato con dati, un database con dati e una migrazione pendente, e un percorso non accessibile; verificare rispettivamente conservazione dei dati, applicazione della migrazione e arresto con errore registrato, osservando il fallimento dei casi non ancora supportati.
- [x] 5.3 Applicare le migrazioni pendenti prima dell'avvio del server, registrando eventuali errori e interrompendo l'avvio; verificare che i test dei punti 5.1 e 5.2 passino.
- [x] 5.4 Aggiornare le istruzioni di avvio e i test esistenti che richiedono una migrazione manuale non più necessaria; verificare che la documentazione descriva il nuovo avvio e che la suite esistente passi.
