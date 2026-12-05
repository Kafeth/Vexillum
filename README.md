# Vexillum

RTS medievale su larga scala nello spirito di *Ashes of the Singularity*: unità simulate una per una (ogni unità vale 16 uomini; nessun tetto, in un 1 contro 1 restano sotto il migliaio in totale), reggimenti comandati come unità, costruzione libera su mappe progettate a mano, simmetriche e con alture e montagne. Più un visualizzatore di replay che funziona senza il gioco.

| Cartella | Contenuto |
|---|---|
| `docs/GDD.md` | Game design document: pilastri, mappe e terreno, economia, municipio e tier, unità, 4 civiltà, IA, roadmap |
| `docs/TUTORIAL.md` | Tutorial: la prima partita in sei passi |
| `docs/UNITS.md` | Guida a tutte le unità, edifici e costi (generata dai dati del gioco con `VexillumTool docs`) |
| `docs/REPLAY_FORMAT.md` | Specifica del formato replay `.vxr` |
| `game/` | Progetto Unity (prototipo M0, ECS/DOTS) |
| `replay-viewer/` | Visualizzatore web dei replay (HTML + JavaScript, nessuna installazione) |
| `tools/VexillumTool/` | Strumento .NET: test del nucleo, generazione di replay d'esempio, verifiche incrociate |
| `samples/` | Replay d'esempio: `esempio.vxr` (partita da zero di 600 s), `partita.vxr` (Grifone contro Selvascura su Valle del Falco, decisa al minuto 24); `samples/ia/` cinque partite fra livelli diversi dell'IA |

## Il prototipo in sintesi

- **Tre risorse**: cibo dalle fattorie, costruibili ovunque; legno e oro da segherie e miniere costruite sui giacimenti fissi e infiniti della mappa, da conquistare e tenere (il nemico distrugge l'estrattore e ci costruisce il suo).
- **Vittoria**: distruggere il Municipio avversario (20.000 punti vita).
- **Mappe fisse e simmetriche** (specchio sull'asse centrale) con colline, valli, mesas e montagne impraticabili: Valle del Falco, Passo del Corvo, Altopiano, Tre Strade, L'Anello, Rocce Sparse. Pendenza e altura contano (±15% di danno).
- **Municipio a 4 tier**, uguale per tutte le civiltà: tier 1 fanteria e arcieri, tier 2 picchieri, tier 3 cavalleria, tier 4 l'unità speciale della civiltà.
- **4 civiltà**: Ordine del Grifone (cavalleria), Lega dei Liberi Comuni (fanteria), Clan di Selvascura (arcieri), Corona di Aldria (polivalente).
- Nessun morale e nessuna rete di rifornimento: un reggimento combatte finché non è annientato. IA a regole, due modalità (partita libera e battaglia campale).
- Simulatore headless in C# puro (`game/Assets/Vexillum/Core/Sim`) per giocare migliaia di partite IA contro IA: `VexillumTool balance`.
- Ogni partita registra un replay `.vxr` nella cartella `Replays` dei dati dell'applicazione.

## Aprire il gioco in Unity

1. Installa **Unity 6.3 LTS** (6000.3.x) da Unity Hub.
2. Unity Hub → *Add* → *Add project from disk* → scegli la cartella `game/`. Il progetto non fissa la versione dell'editor: scegli la 6.3 quando Hub lo chiede.
3. Al primo avvio Unity scarica i pacchetti del `Packages/manifest.json` (Entities 1.5, Burst, Collections, Mathematics, Input System). Se compare la richiesta di abilitare il nuovo Input System e riavviare, puoi accettare o rifiutare: il codice funziona con entrambi i sistemi di input.
4. Apri una scena qualsiasi (anche quella vuota di default) e premi **Play**. Telecamera, luce, terreno e interfaccia si creano da codice: non servono scene o prefab.

Comandi principali: WASD/frecce per la telecamera, rotella per lo zoom fino alla vista strategica, Q/E per ruotare, sinistro per selezionare, destro per muovere o attaccare, destro trascinato per schierare in linea, F per costruire una fattoria, T per evolvere il municipio, Ctrl+1…9 per salvare i gruppi, Spazio per la pausa, F1 per l'aiuto completo.

**Importante:** il runtime Unity (`game/Assets/Vexillum/Runtime`) non è ancora stato portato al sistema libero: usa ancora le regioni e non compila contro il nuovo `Core`. Il nucleo, il simulatore, lo strumento .NET e il visualizzatore sono aggiornati e testati. Le istruzioni qui sotto valgono per il prototipo precedente.

Stato della verifica: il codice è stato compilato fuori da Unity contro le librerie reali di UnityEngine e con stub delle API di Entities, Collections e Burst; il nucleo (regole, mappa, civiltà, replay) è coperto da test automatici. **Non è ancora stato eseguito nell'editor Unity**: aspettati piccoli aggiustamenti al primo avvio (generatori di sorgente di Entities, firme API cambiate tra versioni).

## Visualizzatore di replay

- Apri `replay-viewer/dist/vexillum-replay.html` con un browser (doppio clic, funziona offline) e carica un file `.vxr`, oppure trascinalo nella pagina.
- Per rigenerarlo dopo modifiche ai sorgenti in `replay-viewer/src/`: `node replay-viewer/build.js`.
- Verifica incrociata del lettore JavaScript con quello C#:

```sh
dotnet tools/VexillumTool/bin/Release/net8.0/VexillumTool.dll digest samples/esempio.vxr > cs.txt
node replay-viewer/test/digest.js samples/esempio.vxr > js.txt
diff cs.txt js.txt   # nessuna differenza attesa
```

## Strumento .NET

Richiede .NET 8.

```sh
cd tools/VexillumTool
dotnet build -c Release
dotnet bin/Release/net8.0/VexillumTool.dll test                   # test del nucleo
dotnet bin/Release/net8.0/VexillumTool.dll sample esempio.vxr --battle --map passo-del-corvo   # replay di una partita simulata
dotnet bin/Release/net8.0/VexillumTool.dll balance --mode both --games 30 --map all # campagna di bilanciamento IA contro IA
dotnet bin/Release/net8.0/VexillumTool.dll info esempio.vxr       # riepilogo di un replay
dotnet bin/Release/net8.0/VexillumTool.dll levels --levels difficile,media   # torneo fra livelli dell'IA
dotnet bin/Release/net8.0/VexillumTool.dll perf --map tre-strade  # tempo di calcolo per passo
dotnet bin/Release/net8.0/VexillumTool.dll map altopiano          # rilievo di una mappa in ASCII
dotnet bin/Release/net8.0/VexillumTool.dll docs ../../docs/UNITS.md # rigenera la guida delle unità
```

Il nucleo (`game/Assets/Vexillum/Core`) è C# puro senza dipendenze da Unity: lo stesso codice gira nel gioco e nello strumento.
