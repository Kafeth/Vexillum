# Prova di fumo dell'interfaccia con input reale: menu → partita → costruzione → reclutamento → telecamera (rotazione, zoom, scorrimento)
# → selezione → ordine di movimento. Fallisce se il gioco si chiude o non produce gli screenshot.
# Uso (Linux, Xvfb, python3-xlib):  VEXILLUM_DLL=/percorso/Vexillum.dll python3 ui-smoke.py
import sys; sys.argv = [sys.argv[0], "--no-replay"]
exec(open(__file__.replace("ui-smoke.py", "drive.py")).read())

def hold(keyname, secs):
    kc = d.keysym_to_keycode(XK.string_to_keysym(keyname))
    xtest.fake_input(d, X.KeyPress, kc); d.sync(); time.sleep(secs); xtest.fake_input(d, X.KeyRelease, kc); d.sync()

click(320, 603)              # Gioca
time.sleep(1.0)
shot()                       # partita appena avviata
click(30, 60)                # Fattoria (quadratino)
move(700, 420); time.sleep(0.2)
click(700, 420)              # posa la fattoria
time.sleep(0.5)
click(1245, 487)            # raggruppa da solo (sopra la minimappa)
key("plus"); key("plus"); key("plus")
click(34, 666); click(34, 666); click(34, 666)   # reclute dal Municipio (pannello in basso a sinistra)
time.sleep(14)
hold("e", 0.8)               # ruota
wheel(640, 360, up=True); wheel(640, 360, up=False)
move(600, 300)
xtest.fake_input(d, X.ButtonPress, 2); d.sync()
for i in range(1, 9): move(600 + 30 * i, 300 + 15 * i)
xtest.fake_input(d, X.ButtonRelease, 2); d.sync(); time.sleep(0.3)
shot()
drag(200, 120, 1000, 460)    # riquadro di selezione
click(900, 250, button=3)    # ordine di movimento
time.sleep(2)
shot()
alive = game.poll() is None
log = open(os.path.join(shots, "game.log")).read()
pngs = [f for f in os.listdir(shots) if f.endswith(".png")]
finish()
ok = alive and len(pngs) >= 3 and "Unhandled" not in log and "Exception" not in log
print("UI SMOKE:", "OK" if ok else "FALLITA", "- processo vivo:", alive, "- screenshot:", len(pngs))
sys.exit(0 if ok else 1)
