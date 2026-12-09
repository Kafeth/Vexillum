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

Tutti i tasti si cambiano in **Opzioni → Controlli** (predefiniti qui sotto).

| Azione | Comando |
|---|---|
| Telecamera | frecce (relative alla vista), bordi dello schermo, **Pag su/Pag giù** ruotano, rotella = zoom sul cursore, tasto centrale trascina, clic sulla minimappa. Le lettere restano al pannello comandi |
| Selezione | clic, riquadro, Maiusc aggiunge, doppio clic = stesso tipo, Ctrl+0…9 salva/richiama gruppi (reggimenti e lavoratori), **,** tutto l'esercito |
| Pannello comandi | in basso a sinistra, griglia 3×5 come negli RTS classici: un tasto per casella (**QWERT / ASDFG / ZXCVB**). Lavoratore: **Q** edifici economici, **W** militari, poi il tasto dell'edificio; Esc o **B** torna indietro. Edificio: **Q** addestra la prima unità (Maiusc: cinque). Quando una casella è piena, il suo tasto vale per lei |
| Ordini | destro: muovi/attacca (più soldati si schierano su una griglia); destro trascinato: linea di battaglia; Ctrl+destro: pattuglia; H tieni, M unisci in un blocco |
| Lavoratori | **.** lavoratore libero, **V** addestra al Municipio (Maiusc+V: cinque); destro su un cantiere o un edificio danneggiato: ci lavorano; destro su una segheria o miniera: ci lavorano e la resa sale |
| Costruzione | pannello comandi del lavoratore, oppure clic destro senza selezione: menu accanto al puntatore; clic sul terreno per posare (Maiusc per ripetere), destro annulla; se il posto non va bene, accanto al puntatore compare il motivo |
| Avvisi | quando un tuo reggimento, lavoratore o edificio fuori dallo schermo viene attaccato: corno di guerra, cerchio rosso sulla minimappa, **Spazio** porta la vista sul posto |
| Addestramento, ricerca, formazioni, commercio | pannello dell'edificio o del reggimento selezionato (in basso a sinistra, come negli RTS classici) |
| Altro | Inizio centra sulla selezione, Canc demolisce, F2 nebbia, F3 FPS, F12 screenshot, P pausa, +/− velocità, Esc menu (con **Opzioni**), F1 aiuto |

## Lavoratori

Si parte con 3 lavoratori; altri si addestrano al Municipio (50 cibo, 12 s, senza limite di numero). Solo loro costruiscono: il cantiere viene piazzato e pagato subito, ma avanza solo mentre almeno un lavoratore ci lavora (ognuno in più aggiunge il 60% della velocità). Senza lavoratori selezionati, ci va il più vicino libero. Un lavoratore libero cerca da solo il cantiere più vicino entro 70 m; mandato su un edificio danneggiato, lo ripara. I reggimenti nemici entro una quindicina di metri, le torri e i castelli nemici li feriscono. Mandati con il clic destro su una segheria o una miniera finita, ci restano e ne aumentano la resa: il primo aggiunge il 50% della resa di base, ogni altro l'80% del precedente (rendimenti decrescenti, tetto teorico ×3,5). L'IA addestra e usa i lavoratori allo stesso modo.

I soldati non escono dal Municipio: i fanti si addestrano alla Caserma, gli arcieri al Tiro con l'arco, la cavalleria alla Scuderia, l'assedio al Laboratorio d'assedio. Ogni edificio ha il suo punto di raduno (clic destro sul terreno con l'edificio selezionato): ci vanno solo le unità che escono da lì. Il pannello dell'edificio mostra la coda di produzione: la prima icona è l'unità in addestramento con la barra di avanzamento, poi quelle in coda; un clic su un'icona la annulla (quella in corso è rimborsata). Un riquadro trascinato che contiene solo edifici li seleziona; se ne prende più d'uno dello stesso tipo, l'addestramento si distribuisce fra tutti.

Selezione dei lavoratori: nelle opzioni (Gioco) si sceglie se il riquadro prende i lavoratori insieme all'esercito oppure mai; tenendo Alt mentre si trascina il riquadro si prendono solo i lavoratori. Doppio clic su un lavoratore inattivo: tutti gli inattivi sullo schermo; su uno che lavora: quelli sullo schermo che lavorano allo stesso edificio.

Fattorie: ogni granaio (e il Municipio) ha attorno 8 posti fissi, una griglia 3×3 con il granaio al centro, che si vedono mentre lo si piazza; la fattoria si aggancia al posto libero più vicino. Una fattoria rende il 100% con un lavoratore (clic destro coi lavoratori; chi la costruisce ci resta), il 50% senza. Se il suo granaio cade, non produce.

Incursioni e assedio: le unità normali abbattono gli edifici comuni (fattorie, segherie, miniere, granai, caserme e simili) con metà del danno, mentre contro Municipio, torri, mura e castello fanno solo il 4%: per quelli servono arieti, mangani e baliste. Sulla minimappa ogni giacimento è sempre segnato (triangolo verde il legno, rombo giallo l'oro), con un anello del colore della squadra che ci ha costruito sopra.

## Unità

Ogni addestramento produce un solo soldato, che esce dall'edificio, è subito selezionabile e va al punto di raduno, come negli RTS classici (per esempio fanteria pesante 60 cibo e 30 oro, circa 12 s; arieti e altre macchine invariati). Più soldati si possono unire in un blocco con **M**. L'acqua profonda (mare, laghi, fiumi) non si attraversa; guadi, lingue di sabbia e rive sì. `VexillumTool costs` elenca costi e tempi di ogni unità.

**Esploratore** (Municipio, tasto W nel suo pannello, e Scuderia; 80 cibo, 20 s): a cavallo, veloce, non combatte (un ordine d'attacco diventa uno spostamento). Vede a 170 m e sopra le alture.

**Visione.** La nebbia segue raggi bassi (fanti 55 m, tiratori 62, cavalleria 70, assedio 40, lavoratori 30, edifici 35, Municipio 85) e alti per esploratori (170), torri (190) e castelli (140). Dall'alto si vede più lontano (fino a +60%); dal basso non si vede chi sta su un'altura (a 10 m di dislivello la vista è nulla oltre i 16 m), e creste e bordi coprono la linea di vista; esploratori, torri e castelli vedono sopra le alture. Le unità attaccano da sole solo i nemici che si vedono: chi tiene un'altura colpisce chi sta sotto senza essere visto, e dall'alto i tiratori tirano più lontano.

## Opzioni

Dal menu iniziale o da quello di pausa (Esc). Si salvano in `%LOCALAPPDATA%\Vexillum\impostazioni.txt`.

- **Grafica**: finestra, schermo intero senza bordi o esclusivo; risoluzione; VSync; limite di FPS; antialiasing (al riavvio); dettaglio delle truppe; effetti degli edifici.
- **Audio**: volume generale, musica, effetti, avvisi; silenzio con la finestra in secondo piano.
- **Controlli**: scorrimento ai bordi e sue velocità, velocità di telecamera, rotazione e zoom, trascinamento invertito, rimappatura di tutti i tasti.
- **Gioco**: velocità iniziale, livello dell'IA predefinito, avvisi di attacco, consigli per iniziare, raggruppamento automatico delle reclute, conferma della demolizione, pausa in secondo piano.
- **Interfaccia**: dimensione dei caratteri, FPS, registro, riquadri informativi, etichette dei reggimenti, colori per daltonici (al riavvio).

Il menu iniziale ricorda le ultime scelte (mappa, civiltà, IA, modalità).

## Audio

Musica ed effetti sono **sintetizzati dal gioco all'avvio** (`Audio.cs`): nessun file audio e nessuna licenza di terzi. Un brano modale per liuto pizzicato (Karplus-Strong), bordone e tamburo a cornice, in ciclo e più basso durante le battaglie; effetti per clic, selezione, ordini, posa di un cantiere, edificio completato, nuovo reggimento, lavoratori, errori, spade e frecce negli scontri visibili, avviso di attacco, vittoria e sconfitta. Senza scheda audio il gioco resta muto.

La minimappa è in basso a destra, con il rettangolo della telecamera. L'interfaccia è compatta: solo quadratini con un'icona (tutte le icone sono modelli 3D disegnati con Blender, in `Assets/icons/*.png`, generati da `tools/icons/make_icons.py` — `pip install bpy numpy`, poi `python tools/icons/make_icons.py game/Desktop/Vexillum.Desktop/Assets/icons [filtro]`; se un PNG manca il gioco ripiega su un disegno vettoriale); nome, costo, statistiche e descrizione compaiono nel riquadro grande passando il mouse sopra.

## Modelli 3D

Unità, edifici, alberi, giacimenti e stendardo sono modelli disegnati con Blender: `tools/icons/make_icons.py` (icone) ed `export_models.py` (modelli di gioco, pochi poligoni, in `Assets/models/*.vxm`, formato descritto nello script). I materiali blu dei modelli diventano il colore della squadra. All'esportazione Blender calcola l'occlusione ambientale a raggi e la cuoce nei colori dei vertici (sotto gronde e cornicioni, tra le pietre, al piede dei muri), così i modelli hanno profondità anche con la luce semplice del gioco (`VXM_AO=0` per il vecchio modo). I tetti hanno listelli, tavola di gronda, teste delle travi e corna incrociate in legno. Il sole proietta **ombre vere** (mappa di profondità 4096², ridisegnata ogni fotogramma attorno al centro della vista con i modelli del fotogramma prima: colline, alberi, edifici, soldati e lavoratori; opzione "Ombre del sole"), con luce naturale: sole caldo, cielo azzurro dall'alto, riflesso del suolo dal basso, colori un po' meno saturi e foschia in lontananza. Vegetazione e rocce (`tools/icons/nature.py`) hanno forme irregolari: boschi di abeti a palchi frastagliati e latifoglie a più chiome, cespugli bassi, sassi semisepolti, giacimenti d'oro come rocce con vene e cristalli. I tetti sono in coppi, ardesia o scandole, con il colmo nel colore di squadra. Torce, fucine ed edifici in fiamme sono anche **luci dinamiche** tremolanti (fino a 24, le più vicine al centro della vista) che illuminano terreno, edifici e soldati vicini; si spengono con gli effetti degli edifici. Le unità sono **animate**: nei modelli Blender gambe, zampe dei cavalli e armi sono parti marcate (`with part(...)` in `make_icons.py`, coda `PRT1` del `.vxm` con parte e perno per vertice) che lo shader ruota attorno al loro perno: passo e trotto in marcia, fendenti delle spade, affondi di picche e lance, rinculo di archi e balestre in battaglia, un lieve ondeggiare da fermi. I fanti (fanteria, picchieri, arcieri, balestrieri, campione) sono **figure umane articolate** (`tools/icons/humans.py`): cosce e stinchi con il ginocchio, braccia e avambracci con il gomito, busto, testa con volto; la coda `PRT2` aggiunge per vertice il secondo perno (ginocchio, gomito), e `WorldView.HumanPose` dà la posa: camminata con le ginocchia che si piegano e le braccia in controfase, scudo alzato e fendente dall'alto con il busto, affondi di picca, arco alzato, incoccato, teso fino al viso e rilasciato, balestra imbracciata con rinculo. Anche cavalieri e macchine d'assedio usano queste figure: il cavallo ha zampe con ginocchio e garretto (parti 17-24) e collo (25), galoppa in marcia e scalpita in battaglia, mentre il cavaliere abbassa la lancia in resta o tende l'arco; ariete, mangano e balista hanno i serventi articolati, ruote che girano (15) e trave, braccio o telaio animati (16). Per rigenerarli: `pip install bpy numpy`, poi `python tools/icons/export_models.py game/Desktop/Vexillum.Desktop/Assets/models [filtro]`. Se un file manca, il gioco ripiega sui modelli costruiti da primitive (`Models.cs`); con `VEXILLUM_PROCEDURAL=1` si forzano questi ultimi.

## Multigiocatore (due giocatori)

Dal menu: **Multigiocatore**. Chi crea la partita sceglie mappa, civiltà e modalità, preme *Crea una partita* e gioca con i blu; chi entra sceglie la civiltà, incolla l'indirizzo e gioca con i rossi. Servono due copie **identiche** del gioco (lo stesso zip), altrimenti la partita viene rifiutata.

**Connessione diretta, senza Cloudflare (uno fa da host).** L'host apre la porta TCP 7777 e la schermata mostra l'indirizzo da dare all'amico, `IP-pubblico:7777` (pulsante *Copia*); chi entra lo scrive nel campo dell'indirizzo.
- Il gioco chiede da solo al router di inoltrare la porta (**UPnP**) e la richiude alla fine; l'indirizzo pubblico lo chiede al router o, se non risponde, ad api.ipify.org.
- Se il router non ha l'UPnP attivo, la schermata lo dice: va aperta a mano la porta TCP 7777 verso il computer dell'host (voce «port forwarding» o «virtual server» del router). Alla prima partita Windows chiede il permesso del firewall: va consentito.
- Alcuni operatori non danno un IP pubblico (CGNAT, tipico delle connessioni mobili e di certe fibre): in quel caso la porta aperta non basta. Si usa una **VPN per giochi** (Radmin VPN, ZeroTier, Tailscale: gratuite, si installano entrambi) e l'amico scrive l'indirizzo VPN dell'host, che la schermata elenca tra quelli locali; oppure il link Cloudflare.
- Sulla stessa rete di casa basta l'indirizzo locale mostrato (`192.168.x.x:7777`).

**Link Cloudflare (alternativa, nessuna porta da aprire).** Se `cloudflared.exe` sta accanto a `Vexillum.exe` (lo zip della CI lo include), il gioco avvia anche `cloudflared tunnel --url http://localhost:7777`, che stampa un indirizzo `https://….trycloudflare.com` da dare all'amico.

Da riga di comando: `--host [--no-tunnel]` e `--join INDIRIZZO`. Prova automatica dell'UPnP con un router finto: `Vexillum --upnptest`.

Come funziona: le due simulazioni sono identiche (il nucleo è deterministico) e si scambiano solo i comandi, in *lockstep* con 3 passi (0,3 s) di anticipo; ogni 2 s confrontano un'impronta dello stato (`SimMatch.StateHash`) e, se divergono, la partita si ferma con un avviso. Velocità fissa, nessuna pausa. La connessione è un WebSocket (server minimale in `Net/NetPeer.cs`, nessun permesso di amministratore).

Prova automatica senza finestra: `Vexillum --nettest [--steps N] [--desync]` (ospite e ospitato in due thread, WebSocket reale su localhost; con `--desync` altera di nascosto lo stato di uno dei due e deve rilevarlo).

## Opzioni da riga di comando (prove e screenshot)

`--map --civ --enemy --ai --seed --battle --spectate --play --no-replay --speed --size LxA`, e per gli screenshot senza finestra visibile (Xvfb): `--shot FILE --shot-time SECONDI --center battle|X,Z --zoom Z --yaw R --pitch R --demo`. `--gallery` mostra tutti i modelli di unità ed edifici in fila al centro della mappa, `--icons` la tavola di tutte le icone.

## Prove

`tests/ui-smoke.py` guida il gioco con mouse e tastiera reali (Xvfb + XTEST): menu, costruzione, reclutamento, rotazione/zoom/scorrimento, selezione, ordine di movimento; fallisce se il gioco si chiude. `tests/ui-workers.py` prova lavoratori (selezione col tasto «.», posa di un cantiere, costruzione), addestramento col tasto V, menu di pausa, tutte le schede delle opzioni e l'aiuto.

```sh
VEXILLUM_DLL=$PWD/Vexillum.Desktop/bin/Release/net8.0/Vexillum.dll python3 tests/ui-smoke.py
```

## Stato

Compilato e provato su Linux (Xvfb, rendering software) con partite complete IA contro IA e con input reale. **Il build Windows è pubblicato per cross-compilazione ma non è stato eseguito su Windows**: aspettati qualche aggiustamento (font di sistema, DPI, prestazioni su schede grafiche reali).
