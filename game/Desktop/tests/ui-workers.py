# Prova dell'interfaccia con input reale: lavoratori (selezione, costruzione, ordine), avviso di attacco, schermata delle opzioni.
# Uso (Linux, Xvfb, python3-xlib):  VEXILLUM_DLL=/percorso/Vexillum.dll python3 ui-workers.py
import sys; sys.argv = [sys.argv[0], "--no-replay", "--mute", "--no-settings"]
exec(open(__file__.replace("ui-workers.py", "drive.py")).read())

click(232, 626)              # Gioca
time.sleep(1.5)
key("period")                # lavoratore libero: selezione e vista centrata
time.sleep(0.5)
shot()                       # 1: pannello del lavoratore
key("q"); key("q")           # pannello comandi: edifici economici, poi Fattoria (Q)
move(600, 470); time.sleep(0.3)
shot()                       # 2: fantasma con eventuale motivo del rifiuto
click(600, 470)              # posa: ci va il lavoratore selezionato
time.sleep(0.4)
key("plus"); key("plus")     # velocità ×4
time.sleep(3)
shot()                       # 3: lavoratore al cantiere
key("v"); key("v")           # addestra due lavoratori
time.sleep(6)
key("Escape"); key("Escape") # deseleziona, poi menu di pausa
time.sleep(0.4)
click(640, 319)              # Opzioni
time.sleep(0.5)
for i in range(5):
    click(280 + 144 * i + 70, 128)
    time.sleep(0.3)
    shot()                   # 4–8: schede delle opzioni
click(920, 625)              # Chiudi
time.sleep(0.3)
key("Escape")                # chiude il menu di pausa
time.sleep(0.3)
key("F1"); time.sleep(0.3); shot(); key("F1")   # 9: aiuto
alive = game.poll() is None
log = open(os.path.join(shots, "game.log")).read()
pngs = [f for f in os.listdir(shots) if f.endswith(".png")]
finish()
ok = alive and len(pngs) >= 9 and "Unhandled" not in log and "Exception" not in log
print("UI LAVORATORI:", "OK" if ok else "FALLITA", "- processo vivo:", alive, "- screenshot:", len(pngs))
sys.exit(0 if ok else 1)
