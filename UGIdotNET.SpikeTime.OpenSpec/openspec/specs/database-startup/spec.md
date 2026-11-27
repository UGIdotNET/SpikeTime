# database-startup Specification

## Purpose

Garantire che il database dei task sia pronto prima che l'applicazione inizi a ricevere richieste.

## Requirements

### Requirement: Migrazioni automatiche all'avvio
Il sistema SHALL applicare le migrazioni del database non ancora eseguite prima di accettare richieste.

#### Scenario: Database nuovo
- **WHEN** l'applicazione viene avviata con un percorso configurato per un database inesistente
- **THEN** il sistema crea il database e applica le migrazioni necessarie prima di accettare richieste

#### Scenario: Database esistente con migrazioni pendenti
- **WHEN** l'applicazione viene avviata con un database esistente e migrazioni pendenti
- **THEN** il sistema applica le migrazioni pendenti prima di accettare richieste
- **AND** i task già presenti rimangono disponibili

#### Scenario: Database già aggiornato
- **WHEN** l'applicazione viene riavviata con un database già aggiornato
- **THEN** il sistema non applica nuovamente le migrazioni già eseguite
- **AND** i task già presenti rimangono disponibili

### Requirement: Errore di migrazione all'avvio
Il sistema SHALL interrompere l'avvio e registrare l'errore se non riesce a completare le migrazioni.

#### Scenario: Database non accessibile
- **WHEN** la migrazione fallisce perché il database non è accessibile o non è scrivibile
- **THEN** l'applicazione non accetta richieste
- **AND** l'errore è registrato nei log del server
