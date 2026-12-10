# Prova dell'interfaccia con input reale: Caserma costruita da un lavoratore, coda di produzione, soldati singoli, selezione col clic e col riquadro, ordini di movimento.
# Uso (Linux, Xvfb, python3-xlib):  VEXILLUM_DLL=/percorso/Vexillum.dll python3 ui-army.py
import sys; sys.argv = [sys.argv[0], "--no-replay", "--mute", "--no-settings"]
exec(open(__file__.replace("ui-army.py", "drive.py")).read())

click(232, 626)              # Gioca
time.sleep(1.5)
key("period")                # centra la vista sul primo lavoratore (accanto al Municipio)
time.sleep(0.4)
key("w"); key("q")           # pannello comandi: edifici militari, poi Caserma (Q)
move(700, 470); time.sleep(0.3)
click(700, 470)              # posa la Caserma: ci va il lavoratore selezionato
time.sleep(0.4)
key("plus"); key("plus"); key("plus")   # velocità massima
time.sleep(16)
shot()                       # 1: caserma (finita o quasi)
key("Escape")
drag(505, 270, 625, 395)     # riquadro sul solo Municipio (nessuna unità dentro): deve selezionarlo
time.sleep(0.4)
shot()                       # 2: Municipio selezionato col riquadro
key("Escape")
click(700, 455)              # Caserma
time.sleep(0.4)
key("q", shift=True)         # 5 soldati (Maiusc + prima casella)
time.sleep(0.6)
shot()                       # 3: coda di produzione visibile
time.sleep(14)
shot()                       # 4: soldati usciti dalla Caserma
key("Escape")
drag(380, 200, 800, 520)     # riquadro attorno alla base
time.sleep(0.4)
shot()                       # 3: soldati selezionati
click(900, 420, button=3)    # clic destro: muovi
time.sleep(4)
shot()                       # 4: soldati arrivati
key("Escape")
time.sleep(0.3)
alive = game.poll() is None
log = open(os.path.join(shots, "game.log")).read()
pngs = [f for f in os.listdir(shots) if f.endswith(".png")]
finish()
ok = alive and len(pngs) >= 6 and "Unhandled" not in log and "Exception" not in log
print("UI ESERCITO:", "OK" if ok else "FALLITA", "- processo vivo:", alive, "- screenshot:", len(pngs))
sys.exit(0 if ok else 1)
