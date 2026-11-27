# Design

## Context

L'applicazione Blazor e la migrazione iniziale esistono già, ma la migrazione viene attualmente applicata con un comando manuale. Le specifiche coprono la creazione dei task e l'inizializzazione automatica del database.

## Goals / Non-Goals

**Goals:**

- Impostare una base web .NET 11 con ASP.NET Core e Blazor, estendibile nelle successive iterazioni.
- Conservare i task sul server e renderli consultabili da dispositivi diversi.

**Non-Goals:**

- Implementare autenticazione, presa in carico, completamento, vista giornaliera o calcolo dell'effort in questa iterazione.
- Definire ora fusi orari e regole di ripartizione delle ore.
- Supportare funzionamento offline o distribuzione su più istanze.

## Decisions

### Applicazione Blazor con interattività server

Usare una Blazor Web App ASP.NET Core con interattività server per la pagina di creazione e consultazione. Componenti e logica applicativa girano sul server; browser diversi accedono alla stessa istanza.

Alternativa: Blazor WebAssembly con API separata. Non è necessaria per questa prima funzionalità e aggiunge componenti da gestire. La soluzione scelta richiede connettività attiva.

### Persistenza SQLite sul server

Usare SQLite con Entity Framework Core e una factory di `DbContext` per creare contesti di breve durata per le operazioni, evitando di condividerli lungo il circuito Blazor. Il database deve trovarsi su storage persistente del server, configurabile per ambiente, non nel browser.

Alternativa: PostgreSQL, più adatto a istanze multiple o a un database gestito separatamente, ma non necessario per l'uso personale a istanza singola previsto.

### Migrazione automatica all'avvio

Dopo la configurazione dei servizi e prima di avviare il server HTTP, creare un contesto tramite la factory e applicare le migrazioni EF Core pendenti. Un database inesistente viene creato dalla migrazione; uno già aggiornato non viene ricreato. Il percorso configurato deve essere accessibile e la directory che lo contiene deve esistere.

In caso di errore, registrare i dettagli e interrompere l'avvio senza accettare richieste né sostituire o cancellare il database. Alternativa: mantenere un comando manuale di migrazione; è più semplice separare i privilegi, ma non soddisfa l'inizializzazione automatica richiesta.

### Modello e flusso di creazione

Il task persistito ha un identificativo, titolo, descrizione facoltativa e date di presa in carico e completamento nullable. La creazione lascia entrambe le date vuote; nessun effort viene calcolato o mostrato. Un elenco dei task salvati rende verificabile la disponibilità da altri dispositivi senza anticipare la vista giornaliera.

Il form valida il titolo anche sul server, rifiutando valori vuoti o composti solo da spazi. La conferma è mostrata solo dopo il salvataggio riuscito; un errore viene comunicato senza dichiarare il task creato. I dettagli tecnici dell'errore vanno registrati sul server senza esporli all'utente.

## Risks / Trade-offs

- **Accesso non autenticato** → non esporre l'app su reti non fidate; l'accesso alla rete non equivale a protezione applicativa. Autenticazione e autorizzazione richiedono una modifica successiva.
- **Perdita del file SQLite** → collocare il database su storage persistente e prevedere backup coerenti del database.
- **Singola istanza e scritture concorrenti SQLite** → mantenere le operazioni brevi e segnalare eventuali errori di salvataggio; rivalutare il database prima di scalare.
- **Connessione interrotta** → l'interattività server non funziona offline; non indicare un salvataggio come riuscito senza conferma dal server.
- **Migrazione non riuscita o incompatibile** → bloccare l'avvio, registrare l'errore e mantenere backup coerenti prima degli aggiornamenti.

## Migration Plan

Configurare un percorso persistente e accessibile prima dell'avvio; l'applicazione applica le migrazioni pendenti prima di servire traffico. Prima di un aggiornamento conservare un backup coerente; in caso di rollback, ripristinare la versione precedente dell'app e, se necessario, il backup. Le migrazioni devono mantenere i dati esistenti.
