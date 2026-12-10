# Vexillum

RTS medievale su larga scala nello spirito di *Ashes of the Singularity*: unità simulate una per una (ogni unità vale 16 uomini; nessun tetto, in un 1 contro 1 restano sotto il migliaio in totale), reggimenti comandati come unità, costruzione libera su mappe disegnate e scolpite, simmetriche, con alture a strapiombo, passi stretti, mare, laghi e fiumi. Più un visualizzatore di replay che funziona senza il gioco.

| Cartella | Contenuto |
|---|---|
| `docs/GDD.md` | Game design document: pilastri, mappe e terreno, economia, municipio e tier, unità, 4 civiltà, IA, roadmap |
| `docs/TUTORIAL.md` | Tutorial: la prima partita in sei passi |
| `docs/UNITS.md` | Guida a tutte le unità, edifici e costi (generata dai dati del gioco con `VexillumTool docs`) |
| `docs/REPLAY_FORMAT.md` | Specifica del formato replay `.vxr` |
| `game/Desktop/` | **App Windows in 3D senza Unity** (.NET 8 + Raylib): stesso simulatore, rilievo, unità ed edifici modellati, minimappa e pannello comandi; vedi `game/Desktop/README.md` |
| `game/` | Progetto Unity: il gioco giocabile, costruito sopra il simulatore del nucleo (presentazione con GPU instancing, interfaccia IMGUI) |
| `replay-viewer/` | Visualizzatore web dei replay (HTML + JavaScript, nessuna installazione) |
| `tools/VexillumTool/` | Strumento .NET: test del nucleo, generazione di replay d'esempio, verifiche incrociate |
| `samples/` | Replay d'esempio: `esempio.vxr` (partita da zero di 600 s), `partita.vxr` (Grifone contro Selvascura su Valle del Falco, vinta dal Grifone dopo 36 minuti con la caduta del Municipio); `samples/ia/` cinque partite fra livelli diversi dell'IA |

## Il prototipo in sintesi

- **Tre risorse**: cibo dalle fattorie, negli 8 posti attorno a ogni granaio e al Municipio (piene con un contadino, a metà senza); legno e oro da segherie e miniere costruite sui giacimenti fissi e infiniti della mappa, da conquistare e tenere (il nemico distrugge l'estrattore e ci costruisce il suo).
- **Vittoria**: distruggere il Municipio avversario (10.000 punti vita). È l'unica condizione fuori dalla battaglia campale: restare senza esercito né risorse non fa perdere.
- **Partite a squadre 2 contro 2, 3 contro 3, 4 contro 4** (contro l'IA o in multigiocatore diretto con un amico alleato o avversario, gli altri posti all'IA): basi distribuite sui due lati della mappa, visione condivisa fra alleati, chi perde il Municipio esce dalla partita, vince il lato che distrugge tutti i Municipi avversari.
- **Mura**: 4.500 punti vita, le armi non d'assedio fanno solo il 40% del danno; ogni segmento si migliora in muro di pietra (tier 2, +50% punti vita) e in mura merlate (tier 3, punti vita doppi e arcieri sui camminamenti). I propri soldati e quelli alleati passano, i nemici no.
- **Tutorial** guidato dal menu (12 passi, avversario facile); gruppi di controllo (Ctrl+numero), coda di addestramento, punto di raduno e nebbia di guerra.
- **Dieci mappe fisse e simmetriche** da 1,4 km, scolpite dal rumore su un disegno (non figure geometriche): Valle del Falco, Passo del Corvo, Altopiano, Tre Strade, L'Anello, Rocce Sparse e quattro con l'acqua (Il Golfo, Lo Stretto, Il Fiume, I Laghi). Catene con passi stretti, alture a strapiombo con poche rampe, acqua profonda invalicabile con guadi e lingue di sabbia; 50–58 giacimenti per mappa. Pendenza e altura contano (±15% di danno, più gittata dall'alto).
- **Visione con le alture**: raggi bassi per soldati ed edifici, alti per esploratori e torri; dall'alto si vede di più, dal basso non si vede chi sta sull'altura (salvo esploratori e torri), il terreno copre la linea di vista. Si bersaglia solo ciò che si vede. **Esploratore**: a cavallo, non combatte, dal Municipio e dalla Scuderia; l'IA lo usa per la ricognizione e come vedetta.
- **Municipio a 4 tier**, uguale per tutte le civiltà: tier 1 fanteria e arcieri, tier 2 picchieri, tier 3 cavalleria, tier 4 l'unità speciale della civiltà.
- **4 civiltà**: Ordine del Grifone (cavalleria), Lega dei Liberi Comuni (fanteria), Clan di Selvascura (arcieri), Corona di Aldria (polivalente).
- Nessun morale e nessuna rete di rifornimento: un reggimento combatte finché non è annientato. IA a regole, due modalità (partita libera e battaglia campale).
- Simulatore headless in C# puro (`game/Assets/Vexillum/Core/Sim`) per giocare migliaia di partite IA contro IA: `VexillumTool balance`.
- Ogni partita registra un replay `.vxr` nella cartella `Replay` dei dati dell'applicazione (`Application.persistentDataPath`), con lo stesso registratore dello strumento (`MatchRecorder`).

## Aprire il gioco in Unity

1. Installa **Unity 6.3 LTS** (6000.3.x) da Unity Hub.
2. Unity Hub → *Add* → *Add project from disk* → scegli la cartella `game/`. Il progetto non fissa la versione dell'editor: scegli la 6.3 quando Hub lo chiede.
3. Al primo avvio Unity scarica i pacchetti del `Packages/manifest.json` (solo Input System e moduli standard: niente Entities). Se compare la richiesta di abilitare il nuovo Input System e riavviare, puoi accettare o rifiutare: il codice funziona con entrambi i sistemi di input.
4. Apri una scena qualsiasi (anche quella vuota di default) e premi **Play**. Telecamera, luce, terreno, unità e interfaccia si creano da codice: non servono scene, prefab o asset.
5. Nel menu scegli mappa, civiltà, avversario e livello dell'IA, battaglia campale o partita completa, oppure «Guarda due IA».

Il gioco usa lo stesso simulatore dello strumento .NET (`Core/Sim/SimMatch`): la squadra blu è comandata dal giocatore (`SimSettings.HumanA`), la rossa dall'IA. La simulazione avanza a passo fisso di 0,1 s e la presentazione interpola le posizioni dei soldati; gli ordini diventano `GameCommand` applicati tra un passo e l'altro. Ogni unità simulata (16 uomini) è disegnata come un blocco di 4×4 figure, o come un parallelepipedo da lontano. Nebbia di guerra sul terreno e sulle unità nemiche (F2 la spegne).

Comandi principali: frecce per la telecamera, rotella per lo zoom, Pag su/giù per ruotare, tasto centrale per trascinare, clic sulla minimappa per spostarsi; sinistro per selezionare (riquadro, Maiusc, doppio clic), destro per muovere l'armata o attaccare, destro trascinato per schierare in linea, Ctrl+destro per pattugliare; H tieni la posizione, M unisci; formazioni (linea, colonna, quadrato, cuneo, ordine sparso) dal pannello del reggimento; Ctrl+1…9 salva i gruppi; P pausa, +/− velocità, Esc menu, F1 l'aiuto completo. Pannello comandi in basso a sinistra (griglia 3×5, tasti QWERT/ASDFG/ZXCVB) con sottomenu per costruire, addestramento (un clic = un soldato), ricerca, commercio, raduno e demolizione.

Stato della verifica: il runtime compila senza errori né avvisi fuori da Unity contro le librerie reali di UnityEngine (2021.3; le API usate esistono anche in Unity 6) con il percorso del vecchio Input Manager. Il percorso dell'Input System non si può compilare qui (il pacchetto 1.20.2 richiede Unity 6), ma ogni nome usato (tasti, `Keyboard.current`, `altKey`, `leftCommandKey`, pulsanti, posizione e rotella del mouse, `wasPressedThisFrame`) è stato controllato sul sorgente del pacchetto, e il riferimento `Unity.InputSystem` dell'asmdef corrisponde al nome del suo assembly. La logica di gioco è quella del nucleo, coperta dai test automatici, compresa una partita «dal vivo» con giocatore umano, ordini tra un passo e l'altro e replay riletto. **Non è ancora stato eseguito nell'editor Unity**: aspettati aggiustamenti di presentazione al primo avvio (materiali, proporzioni, leggibilità).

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
