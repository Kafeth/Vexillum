Lavora sul repository Vexillum: RTS medievale su larga scala, simulatore deterministico in C# puro (`game/Assets/Vexillum/Core`), app 3D .NET 8 + Raylib (`game/Desktop`), versione browser WebAssembly, strumento `tools/VexillumTool`, replay `.vxr`.

OBIETTIVO DI QUESTA SESSIONE
[descrivi UNA funzionalità o UN difetto, con il comportamento atteso]

CRITERI DI ACCETTAZIONE (misurabili)
- [es. «il reggimento selezionato cambia formazione dal pannello e il simulatore la applica»]
- [es. «`VexillumTool test` passa; nessuna differenza nei replay deterministici esistenti, salvo dove la modifica la prevede»]

PRIMA DI SCRIVERE CODICE
1. Leggi `README.md`, la sezione pertinente di `docs/GDD.md` (stato e rischi aperti nel §13) e `game/Desktop/README.md`.
2. Individua i file coinvolti e proponi un piano in passi piccoli. Aspetta la mia approvazione se la modifica tocca regole di gioco, bilanciamento o formato replay.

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
