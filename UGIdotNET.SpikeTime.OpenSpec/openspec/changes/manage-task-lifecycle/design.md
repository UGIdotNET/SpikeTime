# Design

## Context

L'app Blazor interattiva server usa SQLite tramite EF Core. `TaskItem` possiede già `StartedAt` e `CompletedAt` nullable; `TaskService` attualmente crea e legge task e la pagina `Home` mostra l'elenco completo. La migrazione automatica avviene prima dell'avvio del server. Per motivazione e comportamenti richiesti vedere proposta e specifica delta.

## Goals / Non-Goals

**Goals:**

- Estendere il servizio e la pagina esistenti senza introdurre un'API separata.
- Calcolare durate e giorni correttamente anche con cambi di offset e client in fusi diversi.
- Proteggere le modifiche concorrenti tra sessioni e i dati esistenti.

**Non-Goals:**

- Autenticazione, sincronizzazione in tempo reale, pause esplicite, timer live o riapertura dei task.
- Registrazione dell'effort manuale o calcolo delle sole ore lavorative.

## Decisions

### Stato, operazioni e concorrenza

Derivare lo stato dalle date: entrambe assenti = da iniziare; solo inizio = in carico; entrambe presenti = completato. Il servizio applica le transizioni solo allo stato consentito e conserva l'istante corrente del server in UTC tramite `TimeProvider`, iniettabile nei test. Ogni richiesta usa un solo riferimento temporale per le validazioni; una conclusione precedente all'inizio viene rifiutata. I task distinti non si bloccano a vicenda.

Introdurre una versione numerica come token di concorrenza EF Core: ogni modifica del task confronta la versione letta dal client e la incrementa atomicamente. Un aggiornamento concorrente, inclusi doppi click o correzioni da un'altra sessione, produce un conflitto visibile e richiede un ricaricamento; non modifica le date. Le correzioni delle date avvengono in un'unica operazione validata sul server.

Alternativa: fidarsi dello stato visualizzato dal browser o usare solo controlli UI. Non protegge dagli aggiornamenti concorrenti né da richieste obsolete.

### Istanti e correzioni nel fuso del browser

Conservare i nuovi valori come `DateTimeOffset` normalizzati a UTC; leggere gli eventuali valori esistenti come istanti, rispettandone l'offset senza reinterpretarli nel fuso del server. Il browser comunica via interoperabilità JavaScript il proprio identificativo di fuso IANA; il server lo risolve usando il database IANA integrato in NodaTime, per conservare le regole storiche anche su Windows. Se il fuso non è disponibile o non è interpretabile, mostrare un errore esplicito, senza usare il fuso del server come ripiego.

I campi di correzione rappresentano data e ora locali e sono precompilati convertendo gli istanti salvati. Il server valida l'esistenza dell'ora locale nel fuso ricevuto, richiede la scelta fra gli offset validi per un'ora ambigua e verifica che la scelta appartenga a quell'insieme. Converte quindi in UTC, rifiuta valori futuri rispetto all'orologio server, inversioni cronologiche e cancellazioni, e salva atomicamente. Le date non ancora registrate non sono modificabili.

Alternativa: salvare solo orari locali o usare l'offset corrente del browser. Entrambe perdono informazioni necessarie per orari ambigui e cambi d'ora storici.

### Effort e giorno locale

Calcolare le durate dagli istanti, senza sottrarre pause. Per i task completati usare l'intervallo semiaperto `[inizio, fine)`; per i task in carico usare `[inizio, ora corrente)` solo per determinare la presenza nella vista, senza mostrare effort. Un intervallo completato di durata nulla compare nel giorno locale del suo istante e ha quota zero.

La quota giornaliera è la durata dell'intersezione tra l'intervallo del task e gli istanti che corrispondono alla data selezionata nel fuso del browser. I confini derivano dalle regole effettive del fuso, non da una durata fissa di 24 ore; gestire anche giorni saltati o transizioni a mezzanotte. Mostrare ore decimali con due cifre dopo la virgola, arrotondando solo per la visualizzazione. La data predefinita è quella corrente nel fuso del browser.

L'elenco dei task non iniziati resta separato e sempre accessibile. Per la prima versione personale, i task possono essere letti con il servizio esistente e filtrati in memoria sugli istanti: SQLite ed EF Core non garantiscono confronti ordinati affidabili sui `DateTimeOffset` come stringhe con offset diversi. Paginazione e indicizzazione dei periodi non sono in ambito.

### Interfaccia e fallimenti

Estendere la pagina corrente con selettore del giorno, elenco dei task attivi, azioni contestuali e correzione delle date già presenti. Visualizzare i valori nel fuso del browser, senza mostrare effort sui task aperti. Le azioni e le correzioni espongono errori e conflitti senza messaggi di successo; in caso di errore di persistenza, registrare i dettagli sul server e preservare i dati inseriti per consentire una nuova prova.

## Risks / Trade-offs

- **Orologio del server non sincronizzato** → usare un'unica fonte temporale iniettabile e documentare la necessità di un orologio server corretto.
- **Database dei fusi non aggiornato o fuso sconosciuto** → aggiornare NodaTime quando cambiano le regole e segnalare esplicitamente i fusi non riconosciuti.
- **Conflitti fra sessioni** → versionamento ottimistico e richiesta esplicita di aggiornare la vista.
- **Rallentamento con molti task** → filtro in memoria limitato all'uso personale; rivalutare un modello indicizzabile se il volume cresce.
- **Arrotondamento** → mantenere la precisione degli istanti nel calcolo e arrotondare soltanto la rappresentazione delle ore.

## Migration Plan

Creare una migrazione EF Core che aggiunga la versione con valore iniziale per i task esistenti, preservando titolo, descrizione e date. L'applicazione la applica tramite il meccanismo di migrazione all'avvio già esistente. Prima dell'aggiornamento eseguire un backup SQLite coerente; per il rollback ripristinare insieme versione precedente dell'app e backup compatibile, evitando di sovrascrivere dati nuovi senza una procedura di recupero concordata.
