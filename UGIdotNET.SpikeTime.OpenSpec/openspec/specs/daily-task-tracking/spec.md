# daily-task-tracking Specification

## Purpose

Consentire la registrazione dei task personali e la consultazione del tempo trascorso nella loro gestione quotidiana.

## Requirements

### Requirement: Creazione di un task
Il sistema SHALL consentire all'utente di creare un task con un titolo obbligatorio e una descrizione facoltativa.

#### Scenario: Creazione con titolo e descrizione
- **WHEN** l'utente inserisce un titolo e una descrizione e salva il task
- **THEN** il sistema registra il task con entrambi i valori e conferma la creazione

#### Scenario: Creazione senza descrizione
- **WHEN** l'utente inserisce un titolo e salva il task senza descrizione
- **THEN** il sistema registra il task e conferma la creazione

#### Scenario: Titolo mancante
- **WHEN** l'utente tenta di salvare un task senza titolo o con un titolo composto solo da spazi
- **THEN** il sistema non crea il task e segnala che il titolo è obbligatorio

### Requirement: Presa in carico separata dalla creazione
Il sistema SHALL creare il task senza prenderlo automaticamente in carico.

#### Scenario: Nuovo task non ancora preso in carico
- **WHEN** l'utente crea un task
- **THEN** il task non ha una data e ora di presa in carico né una data e ora di completamento
- **AND** il sistema non mostra un effort per il task

### Requirement: Disponibilità dei task creati
Il sistema SHALL conservare i task creati in modo che siano consultabili anche da browser e dispositivi diversi.

#### Scenario: Consultazione da un altro dispositivo
- **WHEN** l'utente consulta i task da un altro dispositivo dopo averne creato uno
- **THEN** il task creato è disponibile con il titolo e l'eventuale descrizione salvati

#### Scenario: Salvataggio non riuscito
- **WHEN** il sistema non riesce a salvare un nuovo task
- **THEN** informa l'utente che il salvataggio non è riuscito senza confermare la creazione
