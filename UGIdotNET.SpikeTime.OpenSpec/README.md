# SpikeTime

Applicazione web personale per registrare task, seguirne il ciclo di vita e consultare il tempo trascorso.

## Avvio

Sono necessari l'SDK .NET 11 e uno storage persistente accessibile in scrittura dal processo dell'applicazione. Da PowerShell, nella directory della soluzione:

```powershell
dotnet restore
$env:ConnectionStrings__Tasks = 'Data Source=C:\percorso\persistente\spiketime.db'
dotnet run --project SpikeTime.Web\SpikeTime.Web.csproj
```

Sostituire il percorso con un percorso sul server la cui directory esista già. L'impostazione `ConnectionStrings__Tasks` sovrascrive `ConnectionStrings:Tasks` in `SpikeTime.Web\appsettings.json`; senza sovrascrittura si usa `Data Source=spiketime.db`, relativo alla directory di lavoro dell'app.

All'avvio l'app crea il database se necessario e applica le migrazioni pendenti prima di accettare richieste. Se la migrazione fallisce, l'avvio si interrompe e l'errore viene registrato nei log. Conservare un backup coerente prima degli aggiornamenti. Mantenere sincronizzato l'orologio del server: determina gli istanti e la validazione delle date.

**L'app non ha autenticazione né autorizzazione.** Non esporla su reti non fidate: chi può raggiungerla può accedere ai task. Per accedere da altri dispositivi occorre configurare l'ascolto e la rete dell'host in modo appropriato; la sola appartenenza a una rete privata non costituisce protezione applicativa.

## Uso

Creare un task con titolo obbligatorio e descrizione facoltativa. In **Da iniziare**, selezionare **Prendi in carico**; più task possono essere in carico contemporaneamente. Nella sezione **Task attivi**, selezionare un giorno e usare **Completa** quando il lavoro termina.

La vista e le date usano il fuso del browser; se non è disponibile o non è riconosciuto, viene mostrato un errore invece di usare un altro fuso. Ricaricare la pagina se cambia il fuso del dispositivo. Per i task completati sono mostrate le ore totali e quelle del giorno, arrotondate a due decimali: il tempo trascorso comprende le pause. I task aperti non mostrano effort.

Per correggere date già registrate, scegliere **Correggi date**, inserire i valori locali e salvare. Un'ora inesistente è rifiutata; per un'ora ambigua scegliere l'occorrenza tramite il relativo offset UTC. Non è possibile inserire date future, eliminare date registrate o completare prima della presa in carico. In caso di conflitto con un'altra sessione, usare **Aggiorna vista** prima di riprovare.

Il database dei fusi IANA è incluso in NodaTime: aggiornare la dipendenza per recepire eventuali nuove regole di fuso.

## Backup SQLite

Con Python disponibile sul server, usare l'API di backup SQLite per ottenere una copia coerente anche se il database è in uso. Scegliere una destinazione nuova e conservarla separatamente dallo storage dell'app:

```powershell
python -c "import pathlib,sqlite3,sys; assert pathlib.Path(sys.argv[1]).is_file(), 'Database non trovato'; src=sqlite3.connect(sys.argv[1]); dst=sqlite3.connect(sys.argv[2]); src.backup(dst); dst.close(); src.close()" C:\percorso\persistente\spiketime.db C:\backup\spiketime-backup.db
```

Per ripristinare, arrestare l'app e tutti gli altri processi che accedono al database. Conservare insieme i file correnti `spiketime.db`, `spiketime.db-wal` e `spiketime.db-shm` eventualmente presenti, spostandoli in una directory separata. Copiare quindi il backup coerente come `spiketime.db` nella directory originale, senza riutilizzare i vecchi file WAL/SHM, e riavviare l'app. Le modifiche successive al backup non saranno presenti nel database ripristinato.

Per tornare a una versione precedente dell'app dopo una migrazione, ripristinare anche un backup creato prima dell'aggiornamento e compatibile con quella versione; non usare un database migrato con un'app precedente.

## Test

I test browser richiedono un browser Playwright. Dopo la compilazione, installare Chromium con `pwsh SpikeTime.Tests\bin\Debug\net11.0\playwright.ps1 install chromium`, quindi eseguire `dotnet test SpikeTime.slnx`. In alternativa, con Microsoft Edge installato, impostare `$env:PLAYWRIGHT_BROWSER_CHANNEL = 'msedge'` prima di eseguire i test.
