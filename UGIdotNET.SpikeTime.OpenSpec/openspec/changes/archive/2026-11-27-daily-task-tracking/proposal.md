# Proposal

## Why

Serve un modo per tenere traccia dei task giornalieri e del tempo trascorso tra la loro presa in carico e il completamento, anche usando dispositivi diversi.

## What Changes

- Introdurre un'applicazione web personale per registrare e consultare i task.
- Registrare data e ora di presa in carico e completamento tramite pulsanti che usano l'ora corrente, consentendone anche la modifica manuale.
- Mostrare nella vista giornaliera i task attivi almeno in parte nel giorno selezionato, inclusi quelli che attraversano più giorni.
- Per i task completati, mostrare sia il tempo totale trascorso sia la quota relativa al giorno visualizzato. Il tempo trascorso include le pause; per i task aperti non viene mostrato l'effort.
- Rendere i dati accessibili da browser e dispositivi diversi. L'autenticazione è fuori ambito per il momento.
- Applicare automaticamente le migrazioni del database all'avvio, prima di accettare richieste.

## Capabilities

### New Capabilities

- `daily-task-tracking`: registrazione dei task e consultazione giornaliera del tempo trascorso.
- `database-startup`: inizializzazione e aggiornamento del database durante l'avvio dell'applicazione.

### Modified Capabilities

Nessuna.

## Impact

- Nuova applicazione web e persistenza condivisa dei dati; tecnologia e modalità di conservazione sono da definire.
- Fuso orario e regole di attribuzione delle ore ai giorni sono da precisare nelle specifiche e nel design.
- Senza autenticazione, un'eventuale esposizione pubblica non protegge i dati da accessi non autorizzati.
