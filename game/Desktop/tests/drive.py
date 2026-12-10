# Pilota di prova dell'interfaccia: avvia Xvfb e il gioco, e invia mouse e tastiera reali (XTEST).
# Richiede: Linux, Xvfb, python3-xlib. Variabili: VEXILLUM_DLL (percorso di Vexillum.dll), DOTNET, VEXILLUM_TEST_SHOTS.
# F12 nel gioco salva uno screenshot nella cartella indicata da VEXILLUM_SHOTS.
import subprocess, time, sys, os
from Xlib import X, display
from Xlib.ext import xtest
from Xlib import XK

DISP = ":97"
shots = os.environ.get("VEXILLUM_TEST_SHOTS", "/tmp/vexillum-ui-shots")
os.makedirs(shots, exist_ok=True)
for f in os.listdir(shots): os.remove(os.path.join(shots, f))
xvfb = subprocess.Popen(["Xvfb", DISP, "-screen", "0", "1280x720x24"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
time.sleep(1.5)
env = dict(os.environ, DISPLAY=DISP, VEXILLUM_SHOTS=shots, DOTNET_CLI_TELEMETRY_OPTOUT="1")
args = sys.argv[1:]
game = subprocess.Popen([os.environ.get("DOTNET", "dotnet"), os.environ.get("VEXILLUM_DLL", "Vexillum.dll"), "--size", "1280x720"] + args, env=env, stdout=open(os.path.join(shots, "game.log"), "w"), stderr=subprocess.STDOUT)
time.sleep(4)
d = display.Display(DISP)
root = d.screen().root

# Con il rendering software e le ombre un fotogramma può durare più di 60 ms: VEXILLUM_TEST_HOLD allunga la pressione dei tasti
HOLD = float(os.environ.get("VEXILLUM_TEST_HOLD", "0.06"))

def move(x, y):
    xtest.fake_input(d, X.MotionNotify, x=x, y=y); d.sync(); time.sleep(0.08)
def click(x, y, button=1):
    move(x, y)
    xtest.fake_input(d, X.ButtonPress, button); d.sync(); time.sleep(max(0.07, HOLD))
    xtest.fake_input(d, X.ButtonRelease, button); d.sync(); time.sleep(0.2)
def drag(x1, y1, x2, y2, button=1, steps=8):
    move(x1, y1)
    xtest.fake_input(d, X.ButtonPress, button); d.sync(); time.sleep(0.08)
    for i in range(1, steps + 1):
        move(x1 + (x2 - x1) * i // steps, y1 + (y2 - y1) * i // steps)
    xtest.fake_input(d, X.ButtonRelease, button); d.sync(); time.sleep(0.25)
def key(name, shift=False):
    ks = XK.string_to_keysym(name); kc = d.keysym_to_keycode(ks)
    if shift:
        sk = d.keysym_to_keycode(XK.string_to_keysym("Shift_L")); xtest.fake_input(d, X.KeyPress, sk)
    xtest.fake_input(d, X.KeyPress, kc); d.sync(); time.sleep(HOLD)
    xtest.fake_input(d, X.KeyRelease, kc)
    if shift: xtest.fake_input(d, X.KeyRelease, sk)
    d.sync(); time.sleep(0.25)
def shot(label=""):
    key("F12"); time.sleep(0.5)
def wheel(x, y, up=True):
    move(x, y)
    b = 4 if up else 5
    xtest.fake_input(d, X.ButtonPress, b); d.sync(); xtest.fake_input(d, X.ButtonRelease, b); d.sync(); time.sleep(0.2)
def finish():
    game.terminate(); xvfb.terminate()
    try: game.wait(5)
    except Exception: game.kill()
    print(open(os.path.join(shots, "game.log")).read()[-800:])
    print(sorted(os.listdir(shots)))
