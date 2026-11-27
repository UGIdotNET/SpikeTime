# Tasks

## 1. Migrazione e concorrenza

- [x] 1.1 Scrivere prima i test SQLite per la migrazione di un database esistente e per due sessioni con versioni obsolete; verificare che falliscano prima dell'implementazione.
- [x] 1.2 Aggiungere token di versione e migrazione EF Core, mantenere la migrazione automatica all'avvio e verificare che i dati esistenti sopravvivano e che gli aggiornamenti concorrenti non sovrascrivano la prima modifica.
- [x] 1.3 Documentare nel README backup SQLite coerente, rollback con versione applicativa e backup compatibili, gestione sicura dei file WAL/SHM residui nel ripristino e necessità di un orologio server corretto; verificare che le istruzioni di ripristino esistenti non li trascurino.

## 2. Operazioni sul ciclo di vita

- [x] 2.1 Scrivere prima i test del servizio con orologio controllabile per presa in carico e completamento, task paralleli, transizioni vietate e orologio precedente all'inizio; verificare che falliscano prima dell'implementazione.
- [x] 2.2 Implementare le operazioni con istanti UTC, validazioni server e confronto della versione ricevuta; verificare i test del servizio e la persistenza SQLite dopo la riapertura del database.
- [x] 2.3 Scrivere prima i test per correzioni atomiche valide e invalide, date future, date coincidenti, date assenti e input concorrenti; verificare che falliscano prima dell'implementazione.
- [x] 2.4 Implementare la correzione delle sole date registrate, senza cancellazione o riapertura, e la segnalazione esplicita di conflitti e errori di salvataggio; verificare i test di correzione e che i dati rimangano invariati in caso di errore.

## 3. Fusi e calcolo giornaliero

- [x] 3.1 Scrivere prima test per la conversione delle date locali: fusi diversi, ora inesistente, entrambe le occorrenze ambigue, offset non valido e fuso non disponibile; verificare che falliscano prima dell'implementazione.
- [x] 3.2 Implementare l'interpretazione server del fuso IANA del browser e la scelta dell'occorrenza ambigua, senza fuso sostitutivo; verificare i test di conversione e la validazione delle correzioni.
- [x] 3.3 Scrivere prima test dell'effort totale e delle quote giornaliere per task aperti e completati, periodi su più giorni, mezzanotte, durata zero, cambi d'ora, transizioni a mezzanotte e giorni locali saltati; verificare che falliscano prima dell'implementazione.
- [x] 3.4 Implementare filtro giornaliero e intersezioni su istanti nel fuso del browser, rispettando gli offset dei dati esistenti e arrotondando solo in visualizzazione; verificare i test del calcolo e l'assenza di effort sui task aperti.

## 4. Pagina Blazor e percorsi utente

- [x] 4.1 Scrivere prima test browser per creazione, elenco separato dei task non iniziati, presa in carico e completamento, inclusi più task in carico; verificare che i nuovi scenari falliscano prima dell'implementazione.
- [x] 4.2 Estendere la pagina con selezione del giorno, rilevamento del fuso browser, azioni contestuali e visualizzazione delle ore; verificare i test browser e la vista giornaliera in almeno due fusi.
- [x] 4.3 Scrivere prima test browser per correzioni valide e non valide, selezione di un'ora ambigua, fuso non disponibile, errore di salvataggio e conflitto tra due sessioni; verificare che falliscano prima dell'implementazione.
- [x] 4.4 Implementare la correzione nella pagina e mostrare errori e conflitti senza falsi successi o perdita dei valori inseriti; verificare i test browser e l'aggiornamento delle quote dopo una correzione.
- [x] 4.5 Documentare nel README il flusso di presa in carico, completamento, correzione e vista locale, inclusa la scelta per ore ambigue; verificare che i passaggi corrispondano all'interfaccia.

## 5. Verifica integrata

- [x] 5.1 Eseguire build e suite di test esistenti e nuovi, inclusi avvio con migrazione e regressioni browser; verificare che tutti passino.
- [x] 5.2 Verificare su database aggiornato da una versione precedente il percorso completo creazione, presa in carico, completamento e correzione, inclusi reload e visualizzazione da fusi diversi.
