# Proposal

## Why

I task possono essere creati ma non presi in carico o conclusi. Servono azioni e viste che rendano misurabile il tempo trascorso e permettano di consultare il lavoro di una giornata.

## What Changes

- Consentire la presa in carico e il completamento con registrazione dell'istante corrente, mantenendo separate le due azioni dalla creazione.
- Consentire la correzione manuale delle date già registrate, senza cancellarle o riaprire i task, rifiutando date future o un completamento precedente alla presa in carico.
- Consentire più task contemporaneamente in carico.
- Calcolare per i task completati l'effort come tempo trascorso, pause incluse; non mostrare effort per i task aperti.
- Introdurre una vista giornaliera dei task attivi nel giorno, con effort totale e quota giornaliera nel fuso locale del browser; mantenere accessibili i task non ancora presi in carico.
- Gestire le ore locali inesistenti e permettere di scegliere l'occorrenza delle ore ambigue durante le correzioni.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `daily-task-tracking`: aggiungere gestione degli stati, correzione delle date, calcolo dell'effort e consultazione giornaliera.

## Impact

- Componenti Blazor, logica di gestione task e persistenza delle date esistenti.
- Conversione tra istanti e fuso del browser, con attenzione ai cambi d'ora e alle scritture concorrenti.
- Test del ciclo di vita, delle correzioni e del calcolo dei giorni; nessuna modifica prevista all'autenticazione.
