# Prova dell'interfaccia con input reale: soldati singoli dal Municipio, selezione col clic e col riquadro, ordini di movimento.
# Uso (Linux, Xvfb, python3-xlib):  VEXILLUM_DLL=/percorso/Vexillum.dll python3 ui-army.py
import sys; sys.argv = [sys.argv[0], "--no-replay", "--mute", "--no-settings"]
exec(open(__file__.replace("ui-army.py", "drive.py")).read())

click(232, 626)              # Gioca
time.sleep(1.5)
key("period")                # centra la vista sul primo lavoratore (accanto al Municipio)
time.sleep(0.4)
key("Escape")                # deseleziona
click(565, 335)              # Municipio
time.sleep(0.4)
shot()                       # 1: pannello comandi del Municipio
key("q", shift=True)         # 5 soldati (Maiusc + prima casella)
key("plus"); key("plus"); key("plus")   # velocità massima
time.sleep(14)
shot()                       # 2: soldati usciti dal Municipio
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
ok = alive and len(pngs) >= 4 and "Unhandled" not in log and "Exception" not in log
print("UI ESERCITO:", "OK" if ok else "FALLITA", "- processo vivo:", alive, "- screenshot:", len(pngs))
sys.exit(0 if ok else 1)
