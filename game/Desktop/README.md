# Vexillum Desktop (Windows, senza Unity)

Il gioco come applicazione .NET 8 con grafica 3D ([Raylib-cs](https://github.com/raylib-cs/raylib-cs), OpenGL 3.3), costruita sullo stesso simulatore del nucleo (`../Assets/Vexillum/Core`, compilato dentro il progetto). Nessun motore, nessuna scena, nessun asset: rilievo, unità, edifici, macchine d'assedio e interfaccia sono generati da codice.

## Compilare e avviare

Serve il **.NET SDK 8**.

```sh
# Windows: un solo eseguibile autonomo (non richiede .NET installato), in game/Desktop/dist/win-x64/Vexillum.exe
game\Desktop\build-windows.bat
# oppure da Linux/macOS/Git Bash:
game/Desktop/build-windows.sh        # crea anche dist/Vexillum-win-x64.zip

# Per provarlo senza pubblicare (qualunque sistema con OpenGL 3.3):
cd game/Desktop/Vexillum.Desktop && dotnet run -c Release
```

Dal menu: mappa, civiltà, avversario e livello dell'IA, battaglia campale o partita completa, «Guarda due IA». Le partite registrano un replay `.vxr` in `%LOCALAPPDATA%\Vexillum\Replay`, apribile con il visualizzatore web.

## Comandi

| Azione | Comando |
|---|---|
| Telecamera | WASD/frecce (relativi alla vista), **Q/E** ruotano, rotella = zoom sul cursore, tasto centrale trascina, clic sulla minimappa |
| Selezione | clic, riquadro, Maiusc aggiunge, doppio clic = stessa classe, Ctrl+0…9 salva/richiama gruppi |
| Ordini | destro: muovi/attacca; destro trascinato: linea di battaglia; Ctrl+destro: pattuglia; H tieni, X fermati, M unisci |
| Costruzione | pannello «Costruisci» in alto a sinistra, clic sul terreno per posare (Maiusc per ripetere), destro annulla |
| Addestramento, ricerca, formazioni, commercio | pannello dell'edificio o del reggimento selezionato (in basso a sinistra, come negli RTS classici) |
| Altro | Spazio centra sulla selezione (o sul Municipio), Canc demolisce, F2 nebbia, F3 FPS, F12 screenshot, P pausa, +/− velocità, Esc menu, F1 aiuto |

La minimappa è in basso a destra, con il rettangolo della telecamera. L'interfaccia è compatta: solo quadratini con un'icona (tutte le icone sono modelli 3D disegnati con Blender, in `Assets/icons/*.png`, generati da `tools/icons/make_icons.py` — `pip install bpy numpy`, poi `python tools/icons/make_icons.py game/Desktop/Vexillum.Desktop/Assets/icons [filtro]`; se un PNG manca il gioco ripiega su un disegno vettoriale); nome, costo, statistiche e descrizione compaiono nel riquadro grande passando il mouse sopra.

## Modelli 3D

Unità, edifici, alberi, giacimenti e stendardo sono modelli disegnati con Blender: `tools/icons/make_icons.py` (icone) ed `export_models.py` (modelli di gioco, pochi poligoni, in `Assets/models/*.vxm`, formato descritto nello script). I materiali blu dei modelli diventano il colore della squadra. Per rigenerarli: `pip install bpy numpy`, poi `python tools/icons/export_models.py game/Desktop/Vexillum.Desktop/Assets/models [filtro]`. Se un file manca, il gioco ripiega sui modelli costruiti da primitive (`Models.cs`); con `VEXILLUM_PROCEDURAL=1` si forzano questi ultimi.

## Multigiocatore (due giocatori, link Cloudflare)

Dal menu: **Multigiocatore**.

- **Chi crea la partita** sceglie mappa, civiltà e modalità, poi preme *Crea una partita*. Il gioco apre una porta locale (7777) e avvia `cloudflared tunnel --url http://localhost:7777`, che stampa un indirizzo `https://….trycloudflare.com`: è il link da dare all'amico (pulsante *Copia*). Chi crea gioca con i blu.
- **Chi entra** sceglie la propria civiltà, incolla il link e preme *Entra nella partita*. Gioca con i rossi. Funziona anche con `indirizzo:porta` sulla stessa rete locale (mostrato nella schermata dell'host, senza Cloudflare).
- `cloudflared` è incluso nello zip Windows (`build-windows.sh` lo scarica da github.com/cloudflare/cloudflared). Se manca, mettere `cloudflared.exe` accanto a `Vexillum.exe`, oppure avviarlo a mano con il comando sopra e dare il link che stampa. Servono due copie **identiche** del gioco (lo stesso zip): altrimenti la partita viene rifiutata.
- Da riga di comando: `--host [--no-tunnel]` e `--join LINK`.

Come funziona: le due simulazioni sono identiche (il nucleo è deterministico) e si scambiano solo i comandi, in *lockstep* con 3 passi (0,3 s) di anticipo; ogni 2 s confrontano un'impronta dello stato (`SimMatch.StateHash`) e, se divergono, la partita si ferma con un avviso. Velocità fissa, nessuna pausa. La connessione è un WebSocket (server minimale in `Net/NetPeer.cs`, nessun permesso di amministratore).

Prova automatica senza finestra: `Vexillum --nettest [--steps N] [--desync]` (ospite e ospitato in due thread, WebSocket reale su localhost; con `--desync` altera di nascosto lo stato di uno dei due e deve rilevarlo).

## Opzioni da riga di comando (prove e screenshot)

`--map --civ --enemy --ai --seed --battle --spectate --play --no-replay --speed --size LxA`, e per gli screenshot senza finestra visibile (Xvfb): `--shot FILE --shot-time SECONDI --center battle|X,Z --zoom Z --yaw R --pitch R --demo`. `--gallery` mostra tutti i modelli di unità ed edifici in fila al centro della mappa, `--icons` la tavola di tutte le icone.

## Prove

`tests/ui-smoke.py` guida il gioco con mouse e tastiera reali (Xvfb + XTEST): menu, costruzione, reclutamento, rotazione/zoom/scorrimento, selezione, ordine di movimento; fallisce se il gioco si chiude.

```sh
VEXILLUM_DLL=$PWD/Vexillum.Desktop/bin/Release/net8.0/Vexillum.dll python3 tests/ui-smoke.py
```

## Stato

Compilato e provato su Linux (Xvfb, rendering software) con partite complete IA contro IA e con input reale. **Il build Windows è pubblicato per cross-compilazione ma non è stato eseguito su Windows**: aspettati qualche aggiustamento (font di sistema, DPI, prestazioni su schede grafiche reali).
