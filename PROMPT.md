Lavora sul repository Vexillum: RTS medievale su larga scala, simulatore deterministico in C# puro (`game/Assets/Vexillum/Core`), app 3D .NET 8 + Raylib (`game/Desktop`), versione browser WebAssembly, strumento `tools/VexillumTool`, replay `.vxr`.

OBIETTIVO DI QUESTA SESSIONE
Ridurre i pareggi per tempo nelle partite IA contro IA (oggi il 26% su 864 partite, limite 6000 s; GDD §13, punto 2) senza peggiorare il bilanciamento e senza cambiare il comportamento dell'IA contro un giocatore umano.

CRITERI DI ACCETTAZIONE (misurabili, stessa campagna prima e dopo: stessi semi, mappe, civiltà e livelli)
- Pareggi per tempo ≤ 15% (oggi 26%), con la tabella prima/dopo.
- Vittoria per civiltà: nessuna peggiore di oggi (Grifone 46%, Comuni 61%, Selvascura 47%, Aldria 46%); i Comuni non sopra il 61,3% attuale.
- Vantaggio di lato in partita ≥ 46% (oggi 46,3%) e in battaglia campale 46–54% (oggi 49,0%).
- Ordine dei livelli dell'IA invariato (Difficile > Media > Facile nel torneo `levels`).
- `idlecheck` (giocatore fermo): Municipio abbattuto in mediana entro ±10% di oggi (Media 12,9 min, Difficile 12,6, Facile 20,1).
- `VexillumTool test` passa interamente (1.345 verifiche), determinismo incluso.

PRIMA DI SCRIVERE CODICE
1. Leggi `README.md`, `docs/GDD.md` (§11 sull'IA e §13) e la logica di fine partita e di assalto in `game/Assets/Vexillum/Core/Sim/SimMatch.AI.cs`.
2. Misura la linea di base e DIAGNOSTICA: elenca i pareggi con il flag `--draws` (`tools/VexillumTool/SimCommands.cs`), e per ciascuno guarda vita del Municipio e soldati rimasti. Raggruppa per causa (assalto mai partito, assalto respinto, stallo di risorse, ostacolo del terreno). Non proporre rimedi prima di avere la distribuzione delle cause.
3. Proponi un piano in passi piccoli, un'ipotesi per volta, ognuna misurata con la stessa campagna; scarta e annota quelle senza effetto (nel GDD sono già elencate quelle provate senza esito: ariete con 400 pv e 45% di corazza, scorta degli arieti, quote di assedio). Aspetta la mia approvazione prima di toccare regole di gioco o costi; modifiche solo al comportamento dell'IA sono già autorizzate.
4. Se `dotnet` manca nell'ambiente, prova `apt-get install -y dotnet-sdk-8.0`; se non riesci, dillo e fermati prima di modificare codice che non puoi misurare.

REGOLE
- Il nucleo `Core` non dipende da Unity né da Raylib e resta deterministico: stesso seme e stessi ordini, stesso esito. Niente `DateTime`, `Random` di sistema o ordinamenti instabili nella simulazione.
- Distingui modifiche di simulazione (cambiano l'esito delle partite, richiedono nuova verifica di bilanciamento) da modifiche di sola grafica o interfaccia (non devono cambiarlo).
- Nessuno stub, TODO o funzione vuota: ogni cosa consegnata deve funzionare e essere provata.
- Interfaccia e testi in italiano, coerenti con quelli esistenti. Modelli e icone vengono dagli script Blender in `tools/icons`: non disegnare a mano ciò che ha già un generatore.
- Una fetta verticale per volta (dati → logica → interfaccia), commit piccoli con messaggio in italiano. Non toccare file estranei all'obiettivo.

VERIFICA (obbligatoria, con l'output nella risposta)
- `cd tools/VexillumTool && dotnet build -c Release && dotnet bin/Release/net8.0/VexillumTool.dll test`
- Se tocchi simulazione o IA: `balance` e `levels` con numeri prima/dopo.
- Se tocchi l'app: compila `game/Desktop/Vexillum.Desktop`, esegui gli script in `game/Desktop/tests` e allega uno screenshot.
- Se non puoi eseguire qualcosa, dillo esplicitamente: non dichiarare «funziona» senza averlo visto.

CONSEGNA
Riepilogo in 5 righe: cosa cambia, file toccati, risultati della verifica, ciò che non hai potuto verificare, rischi residui. Poi fermati.
