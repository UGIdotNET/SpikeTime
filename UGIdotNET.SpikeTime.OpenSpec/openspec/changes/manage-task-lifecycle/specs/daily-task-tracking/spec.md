# Spec Delta

## ADDED Requirements

### Requirement: Presa in carico di un task
Il sistema SHALL consentire di prendere in carico un task non ancora iniziato, registrando l'istante corrente come data e ora di presa in carico.

#### Scenario: Presa in carico
- **WHEN** l'utente prende in carico un task non ancora iniziato
- **THEN** il task risulta in carico con la data e ora correnti
- **AND** la data e ora di completamento rimangono assenti

#### Scenario: Più task contemporaneamente in carico
- **WHEN** l'utente prende in carico un task mentre un altro task è già in carico
- **THEN** entrambi i task rimangono in carico indipendentemente

#### Scenario: Presa in carico non valida
- **WHEN** viene richiesta la presa in carico di un task già iniziato o completato
- **THEN** il sistema non modifica le date e segnala che l'operazione non è consentita

### Requirement: Completamento di un task
Il sistema SHALL consentire di completare un task in carico, registrando l'istante corrente come data e ora di completamento.

#### Scenario: Completamento
- **WHEN** l'utente completa un task in carico e l'istante corrente non precede la presa in carico
- **THEN** il task risulta completato e conserva la presa in carico
- **AND** il completamento è registrato all'istante corrente

#### Scenario: Completamento non valido
- **WHEN** viene richiesto il completamento di un task non iniziato o già completato, oppure l'istante corrente precede la presa in carico
- **THEN** il sistema non modifica le date e segnala che l'operazione non è consentita

### Requirement: Correzione delle date registrate
Il sistema SHALL consentire di correggere le date e ore già registrate senza cancellarle o riaprire un task completato.

#### Scenario: Correzione valida
- **WHEN** l'utente corregge le date registrate con valori non futuri e il completamento non precede la presa in carico
- **THEN** il sistema salva le correzioni e mantiene invariato lo stato del task

#### Scenario: Valori non validi
- **WHEN** l'utente tenta di cancellare una data registrata, inserire una data futura o anticipare il completamento rispetto alla presa in carico
- **THEN** il sistema rifiuta l'intera correzione, mantiene le date precedenti e segnala il problema

#### Scenario: Date non ancora registrate
- **WHEN** un task non ha ancora una data di presa in carico o di completamento
- **THEN** la data assente non può essere inserita tramite la correzione manuale
- **AND** la relativa azione di presa in carico o completamento rimane necessaria

### Requirement: Interpretazione delle date locali
Il sistema SHALL interpretare le correzioni nel fuso locale del browser, distinguendo le occorrenze ambigue e rifiutando le ore locali inesistenti.

#### Scenario: Ora locale ambigua
- **WHEN** l'utente inserisce un'ora locale che corrisponde a due istanti durante un cambio d'ora
- **THEN** il sistema richiede la scelta dell'occorrenza prima di salvare
- **AND** salva l'istante corrispondente alla scelta

#### Scenario: Ora locale inesistente
- **WHEN** l'utente inserisce un'ora locale che non esiste nel fuso del browser
- **THEN** il sistema rifiuta la correzione e segnala il problema senza modificare le date

#### Scenario: Fuso non disponibile
- **WHEN** il sistema non riesce a determinare o interpretare il fuso locale del browser
- **THEN** segnala l'errore e non salva correzioni interpretate con un fuso sostitutivo

### Requirement: Effort dei task completati
Il sistema SHALL mostrare l'effort totale dei task completati come differenza tra gli istanti di completamento e presa in carico, pause incluse.

#### Scenario: Calcolo dell'effort
- **WHEN** un task è completato
- **THEN** il sistema mostra l'effort totale espresso in ore sulla base del tempo effettivamente trascorso tra le date registrate

#### Scenario: Task aperto
- **WHEN** un task non è ancora completato
- **THEN** il sistema non mostra l'effort, nemmeno come stima provvisoria

#### Scenario: Date coincidenti
- **WHEN** le date di presa in carico e completamento coincidono
- **THEN** il sistema mostra un effort pari a zero ore

### Requirement: Vista giornaliera dei task
Il sistema SHALL mostrare per un giorno selezionato i task attivi almeno in parte in quel giorno, interpretato nel fuso locale del browser.

#### Scenario: Task su più giorni
- **WHEN** un task è attivo durante più giorni locali
- **THEN** compare nella vista di ciascuno di quei giorni

#### Scenario: Task in carico
- **WHEN** un task è in carico e il periodo dalla presa in carico all'istante corrente interseca il giorno selezionato
- **THEN** il task compare nella vista di quel giorno senza mostrare effort

#### Scenario: Task non ancora iniziati
- **WHEN** l'utente consulta la vista giornaliera
- **THEN** i task non ancora presi in carico rimangono accessibili separatamente dalla vista dei task attivi

#### Scenario: Conclusione alla mezzanotte
- **WHEN** un task iniziato prima termina esattamente all'inizio di un giorno locale
- **THEN** non compare come attivo in quel giorno

#### Scenario: Durata nulla
- **WHEN** un task ha presa in carico e completamento coincidenti
- **THEN** compare nel giorno locale contenente quell'istante

#### Scenario: Fuso non disponibile
- **WHEN** il sistema non riesce a determinare o interpretare il fuso locale del browser
- **THEN** segnala l'errore e non presenta una vista giornaliera calcolata in un fuso sostitutivo

### Requirement: Quota giornaliera dell'effort
Il sistema SHALL mostrare per ciascun task completato nella vista giornaliera sia l'effort totale sia la quota di tempo trascorso nel giorno selezionato.

#### Scenario: Task a cavallo della mezzanotte
- **WHEN** un task completato attraversa più giorni locali
- **THEN** ciascuna vista giornaliera mostra solo la quota del periodo che ricade nel giorno selezionato e mostra anche l'effort totale

#### Scenario: Giorno con cambio d'ora
- **WHEN** un task completato attraversa un cambio d'ora legale o solare
- **THEN** la quota giornaliera e l'effort totale riflettono il tempo realmente trascorso, non la sola differenza tra gli orari locali

#### Scenario: Correzione delle date
- **WHEN** l'utente salva una correzione valida delle date di un task completato
- **THEN** l'effort totale, le quote e i giorni in cui il task compare riflettono le date corrette

### Requirement: Operazioni concorrenti e errori di salvataggio
Il sistema SHALL evitare che un'operazione basata su uno stato non più attuale sovrascriva modifiche precedenti.

#### Scenario: Azione da una vista non aggiornata
- **WHEN** un'azione o correzione viene inviata dopo che un'altra sessione ha modificato il task
- **THEN** il sistema non sovrascrive la modifica precedente
- **AND** informa l'utente del conflitto e richiede di aggiornare la vista

#### Scenario: Salvataggio non riuscito
- **WHEN** il sistema non riesce a salvare una presa in carico, un completamento o una correzione
- **THEN** informa l'utente senza confermare l'operazione come riuscita
