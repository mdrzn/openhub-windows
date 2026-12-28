<div align="center">

<img src="src/OpenHub.App/OpenHub.svg" width="72" alt="">

# <a href="https://github.com/mdrzn/openhub-windows/releases"><img align="right" height="20" src="https://img.shields.io/github/downloads/mdrzn/openhub-windows/total?color=2ea44f" alt="Download delle release"></a> <a href="README.it.md" title="Italiano"><img align="right" width="22" height="22" src="https://github.githubassets.com/images/icons/emoji/unicode/1f1ee-1f1f9.png?v8" alt="IT"></a><a href="README.md" title="English"><img align="right" width="22" height="22" src="https://github.githubassets.com/images/icons/emoji/unicode/1f1ec-1f1e7.png?v8" alt="EN"></a>&nbsp; OpenHub for Windows

**Configura le periferiche Logitech da un’unica app nell’area di notifica.**

[Scarica per Windows x64](https://github.com/mdrzn/openhub-windows/releases/tag/v0.16.3) · [Dispositivi supportati](#device-support) · [Schermate](#screenshots) · [Compila dai sorgenti](#build-from-source)

![Tour di OpenHub che mostra la galleria dispositivi, le assegnazioni del mouse, l'illuminazione, la pittura della tastiera, gli altoparlanti, il caschetto, la sincronizzazione e i controlli della fotocamera](docs/images/tour.gif)

</div>

Scegli un dispositivo, fai clic su una zona e prova un colore. Puoi colorare insieme i tasti WASD, abbassare il subwoofer di notte o vedere il volume delle cuffie anche quando le casse sono l’uscita predefinita. OpenHub salva i profili sul PC e può cambiarli quando passi da un’app all’altra.

## Primi passi

1. Scarica **OpenHub-0.16.3-win-x64.zip** da [Releases](https://github.com/mdrzn/openhub-windows/releases/tag/v0.16.3). Estrai l'archivio ed esegui **OpenHub.exe**. La compilazione include il runtime .NET. Eseguilo come un utente Windows normale.
2. All’avvio sei in modalità anteprima. Se G HUB è installato, OpenHub può leggerne le impostazioni locali. Controlla i profili importati, i nomi delle app e le scorciatoie suggerite. Salva il profilo prima di attivare il controllo delle periferiche.
3. Chiudi G HUB e il suo processo in background. Apri il menu **…** di OpenHub e scegli **Enable control**. Quando nessuna app corrisponde a una regola, si attiva il profilo Desktop.
4. Apri **Lighting**. Quando modifichi il profilo attivo vedi le modifiche in tempo reale sulle periferiche collegate. Scegli **Save lighting** per salvarle o **Revert** per scartarle. Con **Ctrl+Z** e **Ctrl+Y** puoi confrontare le modifiche.

Quando chiudi la finestra, OpenHub resta nell’area di notifica. Prima di tornare a G HUB scegli **Release devices** o **Quit** dal menu dell’icona. OpenHub prova a ripristinare la sensibilità e la frequenza di polling precedenti del mouse, poi restituisce al firmware il controllo delle luci.

## Assegna una scorciatoia

Apri **Shortcuts** sul G502 HERO o sulla G512. Trascina un’azione dalla libreria su un pulsante, oppure seleziona un pulsante e fai clic sull’azione. Puoi cercare in tutte le categorie o attivare **Macro** per creare una sequenza.

Per rimuovere un’azione, fai clic destro sul pulsante assegnato o sulla sua etichetta e scegli **Remove assignment**. Puoi anche usare il pulsante rosso accanto all’azione selezionata. **Undo** annulla l’ultima modifica. Con **Save profiles** applichi le modifiche.

<a id="device-support"></a>

## Dispositivi supportati

Questa anteprima supporta modelli USB specifici. Se un modello simile non compare, controlla il suo ID prodotto in Gestione dispositivi di Windows.

| Dispositivo | USB PID | Controlli |
| --- | --- | --- |
| G502 HERO cablato | C08B | DPI, frequenza di polling, test pulsanti, scorciatoie, barre DPI indipendenti e logo |
| G512 | C33C | RGB per singolo tasto, gruppi, selezione tramite trascinamento, effetti e scorciatoie sui tasti funzione. La tastiera a schermo ha il layout ISO italiano. |
| G560 | 0A78 | Quattro zone di illuminazione, volume altoparlante e mute, bassi fissi o livelli separati giorno e notte |
| G733 | 0B1F | Batteria, due zone di illuminazione, risparmio energetico, livello del microfono e indicatore a schermo del volume delle cuffie |
| C920 | 082D | Anteprima in tempo reale, zoom, messa a fuoco, esposizione, controlli colore e preset locali |

**Limiti.** Il supporto del driver varia. G560 EQ e DTS non sono disponibili. Le associazioni di scorciatoie possono coesistere con l'azione originale del pulsante. Rivisualizzale prima di attivarle. I profili vengono applicati dall'app mentre è in esecuzione. Il centro firmware controlla le elenchi Logitech e può preparare gli aggiornamenti verificati selezionati dal venditore. OpenHub non flash il firmware da solo.

**Artwork.** Le foto dei dispositivi in queste schermate provengono da un'installazione locale di G HUB. Non sono incluse nell'eseguibile. OpenHub controlla anche `%APPDATA%\OpenHub\Artwork` per immagini locali denominate `front_hero.png`, `side_hero.png`, `G502.png`, `G512.png`, `G560.png`, `G733.png` e `C920.png`. I sovrapposti di illuminazione dipendono dalla disposizione dell'immagine corrispondente.

### Aiutaci a testare un dispositivo (anteprima 0.16)

La galleria mostra i dispositivi supportati rilevati su questo PC. Scegli **Show offline** per vedere il resto del catalogo. Con **Refresh** aggiorni subito l’elenco. I controlli hardware rimangono disabilitati per gli ID prodotto sconosciuti.

1. Lascia disattivato il controllo in tempo reale. Riattiva il dispositivo e apri **Devices → Device support**. Seleziona l’interfaccia Logitech corrispondente. I prodotti da verificare compaiono per primi. Dopo aver collegato un dispositivo scegli **Rescan**.
2. Per un collegamento via cavo o un’interfaccia dedicata scegli **Check this device**. Per un ricevitore condiviso usa **Check devices on a shared receiver**. Vengono letti gli slot 1–6, inclusi gli altri dispositivi associati che rispondono. Le webcam e i dispositivi HID standard potrebbero essere privi di interfaccia HID++.
3. Scegli **Run read-only checks**. Un risultato stabile indica che due letture del protocollo e della tabella delle funzionalità coincidono. Le assegnazioni dei pulsanti, l’illuminazione e gli altri controlli restano da verificare. Un timeout può dipendere da un dispositivo in sospensione, da uno slot vuoto o da un protocollo non supportato.
4. Analizza il report. Contiene codici prodotto e di utilizzo, versioni del protocollo, indirizzi, metadati delle funzionalità e risultati dei controlli. Questa combinazione può rivelare la tua configurazione hardware. Rimuovi gli slot non pertinenti prima di pubblicarlo. Nessun report viene inviato automaticamente.
5. Usa **Copy short reply** per la chat o Reddit, **Copy report** per tutti i dettagli o **Save .txt** per creare un allegato. Rispondi dove hai scoperto OpenHub, indicando il modello, il tipo di collegamento e il controllo che ti serve. Queste opzioni funzionano anche senza account GitHub.

Se preferisci GitHub, cerca [problemi esistenti](https://github.com/mdrzn/openhub-windows/issues) e aggiungi un commento o apri un problema **Supporto dispositivo**. Includi il modello, la connessione, il controllo più utile mancante e se puoi testarlo. Se non appare nulla, segnala questo invece.

<a id="screenshots"></a>

## Screenshot

Clicca qualsiasi screenshot per visualizzarlo a grandezza completa. Il tour utilizza un profilo Desktop di esempio.

| Galleria dispositivi | Sensibilità e assegnazioni del mouse |
| --- | --- |
| [![Galleria dispositivi](docs/images/devices.png)](docs/images/devices.png) | [![Mappa pulsanti G502 e DPI](docs/images/mouse.png)](docs/images/mouse.png) |
| **Illuminazione G502** | **Editor per tasto singolo G512** |
| [![Barre DPI e logo](docs/images/lighting.png)](docs/images/lighting.png) | [![WASD selezionato sulla tastiera](docs/images/keys.png)](docs/images/keys.png) |
| **Zone audio G560** | **Illuminazione cuffia G733** |
| [![Illuminazione altoparlanti](docs/images/speakers.png)](docs/images/speakers.png) | [![Illuminazione cuffia](docs/images/headset.png)](docs/images/headset.png) |
| **Sincronizzazione illuminazione** | **Controlli C920** |
| [![Effetti illuminazione sincronizzata](docs/images/sync.png)](docs/images/sync.png) | [![Controlli fotocamera con anteprima fermata](docs/images/camera.png)](docs/images/camera.png) |

## Controlli quotidiani

- **G502** · Fai clic su un’etichetta del mouse per assegnare una scorciatoia. Le tre tacche DPI possono restare accese a qualsiasi sensibilità. Il logo ha un effetto indipendente.
- **G512** · Trascina per selezionare i tasti, usa Ctrl+clic per affinare la selezione o scegli un gruppo. Modifica il colore di base per conservare i colori assegnati ai singoli tasti.
- **G560** · In Sound puoi salvare un livello fisso per i bassi o scegliere Auto. La fascia diurna va dalle 09:00 alle 23:00 locali. Ogni fascia ha un cursore dedicato.
- **G733** · Attiva l’indicatore a schermo per vedere come cambia il volume quando giri la rotella delle cuffie, anche con le casse come uscita predefinita.
- **C920** · Scegli Preview e regola Lens o Image guardando l’anteprima. Le modifiche agiscono direttamente sul driver. Undo session ripristina i valori precedenti. L’anteprima termina quando cambi pagina, riduci a icona o nascondi OpenHub.
- **Sync lighting** · Wave, Pulse, Screen e Audio sostituiscono temporaneamente i colori dei dispositivi, incluse le zone impostate su Off. Con Stop sync ripristini le luci del profilo.

## Privacy e dati locali

OpenHub salva profili, regole per app, preset della webcam e stato dei widget in `%APPDATA%\OpenHub`. Legge il database di G HUB in sola lettura. Per cambiare profilo usa il nome dell’eseguibile in primo piano. Screen campiona i colori dello schermo, Audio usa il suono in riproduzione e l’anteprima della webcam elabora il video in locale. Il controllo firmware contatta il supporto Logitech.

Prima di inviare un problema, rimuovi percorsi personali, nomi di applicazione, numeri di serie e identificatori del dispositivo dall'output diagnostico. Mantieni i file di profilo, le catture USB e i dump di probe privati.

<a id="build-from-source"></a>

## Compilazione dai sorgenti

Usa il .NET 10 SDK selezionato da [global.json](global.json). Esegui questi comandi dalla radice del repository in PowerShell.

```powershell
dotnet build OpenHub.slnx -c Release
dotnet test tests/OpenHub.Core.Tests -c Release
dotnet publish src/OpenHub.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -o dist/app
```

L'applicazione WPF gira su Windows. La soluzione supporta anche la cross-compilazione con `bash scripts/publish-app.sh` quando l'SDK è installato sotto `$HOME/.dotnet`. Quel script costruisce l'app e il CLI diagnostico hardware opzionale.

| Flag di avvio | Comportamento |
| --- | --- |
| `--inspect` | Apri una finestra di test isolata in sola lettura |
| `--tray` | Inizia con la finestra nascosta |
| `--live` | Richiedi il controllo con i profili salvati |
| `--shortcuts` | Imposta le scorciatoie da tastiera per Arm con il controllo in tempo reale |

## Licenza

[Licenza pubblica generale GNU versione 3](LICENSE). OpenHub è un progetto indipendente. Logitech e i nomi dei prodotti appartengono ai rispettivi proprietari.
