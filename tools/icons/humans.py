"""Figure umane articolate per i modelli di gioco della fanteria (tools/icons/export_models.py).

Corpo con proporzioni umane: piedi, stinchi e cosce con ginocchio, cintura, gonnellino della tunica, busto più largo
alle spalle, collo, testa con naso, occhi e capelli, braccia con gomito e mani. Ogni pezzo è una parte animata
(lib.part): il gioco ruota cosce e stinchi, braccia e avambracci attorno ad anca, ginocchio, spalla e gomito,
e piega il busto in avanti nei colpi. Le armi stanno nella parte dell'avambraccio che le tiene.

Convenzioni: Blender, Z in alto, la figura guarda +Y. Lato "L" (scudo, arco) a +X; lato "R" (arma) a -X.
Il gioco ruota attorno all'asse X: un angolo negativo porta un arto in avanti.
"""
import math
from lib import *  # noqa
import lib
import make_icons as mi

PI = math.pi


def part(tag, pivot, pivot2=None):
    return lib.part(tag, pivot, pivot2, world=True)

# Parti animate (devono coincidere con lo shader di Models.cs)
THIGH = {"L": 6, "R": 7}
SHIN = {"L": 8, "R": 9}
UPPER = {"L": 10, "R": 11}
FORE = {"L": 12, "R": 13}
BODY = 14

HIP_X, HIP_Z, KNEE_Z = 0.14, 1.0, 0.55
SHO_X, SHO_Z, ELB_X, ELB_Z, WRI_Z = 0.36, 1.52, 0.38, 1.18, 0.88
WAIST = (0.0, 0.0, 1.05)
HAIR = (0.30, 0.20, 0.12)
BOOT = (0.22, 0.15, 0.10)


def sx(s):
    return 1.0 if s == "L" else -1.0


def hand_pos(s):
    return (sx(s) * ELB_X, 0.02, 0.82)


def hand(s):
    """Oggetti tenuti in mano: seguono spalla e gomito di quel lato."""
    return part(FORE[s], (sx(s) * SHO_X, 0, SHO_Z), (sx(s) * ELB_X, 0, ELB_Z))


def body():
    return part(BODY, WAIST)


def human(tunic, sleeves=None, trousers=DWOOD, boots=BOOT, skin=SKIN, belt=LEATHER, skirt=True, hair=HAIR, face=True):
    sleeves = sleeves or tunic
    for s in "LR":
        x = sx(s) * HIP_X
        hip, knee = (x, 0, HIP_Z), (x, 0.02, KNEE_Z)
        with part(THIGH[s], hip):
            beam((x, 0, HIP_Z + 0.04), knee, 0.25, trousers, 8)
        with part(SHIN[s], hip, knee):
            sphere(knee, 0.12, trousers)
            beam(knee, (x, 0.0, 0.1), 0.2, boots, 8)
            box((x, 0.07, 0.06), (0.17, 0.34, 0.12), boots, 0)
    with body():
        cyl((0, 0, HIP_Z), 0.27, 0.18, belt, 12)
        box((0, 0.27, HIP_Z), (0.12, 0.04, 0.12), GOLD, 0)  # fibbia
        if skirt:
            cyl((0, 0, 0.87), 0.34, 0.32, tunic, 12, r2=0.28)
        cyl((0, 0, 1.28), 0.25, 0.46, tunic, 12, r2=0.32)
        sphere((0, 0, 1.5), 0.33, tunic, (1, 0.78, 0.3))
        cyl((0, 0, 1.63), 0.08, 0.14, skin, 8)
        if face:
            sphere((0, 0, 1.83), 0.2, skin, (0.95, 1.0, 1.1))
            box((0, 0.2, 1.8), (0.05, 0.07, 0.09), skin, 0)
            for ex in (-0.07, 0.07):
                box((ex, 0.18, 1.87), (0.04, 0.03, 0.03), DARK, 0)
            if hair:
                sphere((0, -0.03, 1.9), 0.205, hair, (1, 1, 0.78))
    for s in "LR":
        sho, elb = (sx(s) * SHO_X, 0, SHO_Z), (sx(s) * ELB_X, 0, ELB_Z)
        with part(UPPER[s], sho):
            sphere(sho, 0.12, sleeves)
            beam(sho, elb, 0.17, sleeves, 8)
        with hand(s):
            sphere(elb, 0.09, sleeves)
            beam(elb, (sx(s) * ELB_X, 0.01, WRI_Z), 0.14, skin, 8)
            sphere(hand_pos(s), 0.085, skin)


def sword_r(s=0.62):
    """Spada nella mano destra, lama in avanti e un po' in alto (impugnatura nella mano)."""
    h = hand_pos("R")
    with hand("R"):
        mi.sword((h[0], h[1] + 0.2, h[2] + 0.05), s, rot=(-PI / 2 + 0.25, 0, 0))


# ───────────── Fanti ─────────────

def g_fanteria_leggera():
    """Fanti di scorta: tunica nel colore di squadra, maniche di cuoio, berretto, scudo tondo e spada corta."""
    human(BLUE, sleeves=(0.62, 0.45, 0.3), trousers=(0.35, 0.3, 0.28))
    with body():
        sphere((0, -0.02, 1.93), 0.215, BLUE_D, (1, 1, 0.62))
        cyl((0, 0, 1.88), 0.225, 0.05, LEATHER, 12)
    with hand("L"):
        mi.round_shield((0.52, 0.06, 1.0), 0.42, BLUE, rot=(-PI / 2, 0, -0.6))
    sword_r(0.6)


def g_arcieri():
    """Arcieri: cappuccio, faretra sulla schiena, arco nella sinistra; la destra tende la corda."""
    green, dgreen = (0.24, 0.50, 0.28), (0.17, 0.38, 0.21)
    human(BLUE, sleeves=green, trousers=(0.36, 0.30, 0.22), hair=None)
    with body():
        sphere((0, -0.03, 1.86), 0.225, dgreen, (1, 1.05, 1.08))
        cone((0, -0.24, 1.86), 0.12, 0.3, dgreen, 8, rot=(1.9, 0, 0))
        box((0, -0.06, 1.47), (0.62, 0.5, 0.12), dgreen, 0)  # mantellina
        cyl((0.12, -0.32, 1.32), 0.11, 0.7, LEATHER, 8, rot=(0.25, 0, -0.3))
        for i in range(3):
            beam((0.08 + i * 0.05, -0.38, 1.6), (0.15 + i * 0.05, -0.45, 1.9), 0.035, RED)
    h = hand_pos("L")
    with hand("L"):
        # arco tenuto basso e orizzontale, dorso verso terra: alzando il braccio in avanti si raddrizza in verticale
        mi.bow((h[0] + 0.03, h[1] + 0.05, h[2] + 0.42), 0.85, rot=(-PI / 2, PI / 2, 0))


def g_fanteria_pesante():
    human(STEEL, sleeves=DSTEEL, trousers=DSTEEL, boots=(0.3, 0.3, 0.34), belt=DARK)
    with body():
        box((0, 0.27, 1.12), (0.34, 0.05, 0.7), BLUE, 0)  # sopravveste
        box((0, 0.29, 1.3), (0.06, 0.02, 0.4), GOLD, 0)
        mi.helmet((0, 0, 1.87), STEEL, mi.CREST, True, 0.62)
    with hand("L"):
        mi.kite_shield((0.55, 0.1, 1.0), 0.62, BLUE, rot=(0, 0, -0.6))
    sword_r(0.68)


def g_picchieri():
    human((0.55, 0.42, 0.3), sleeves=BLUE, trousers=DWOOD)
    with body():
        mi.helmet((0, 0, 1.87), DSTEEL, None, False, 0.6)
        box((0, 0.26, 1.25), (0.4, 0.05, 0.4), BLUE, 0)
    h = hand_pos("R")
    d = (0.0, 0.55, 0.835)  # picca inclinata in avanti
    a = (h[0], h[1] - 0.9 * d[1], h[2] - 0.9 * d[2])
    b = (h[0], h[1] + 3.3 * d[1], h[2] + 3.3 * d[2])
    with hand("R"):
        beam(a, b, 0.08, WOOD)
        cone((b[0], b[1] + 0.12, b[2] + 0.18), 0.1, 0.45, STEEL, 8, rot=(-0.58, 0, 0))


def g_balestrieri():
    human((0.40, 0.32, 0.45), sleeves=BLUE, trousers=DWOOD)
    with body():
        mi.helmet((0, 0, 1.87), DSTEEL, None, True, 0.6)
        box((0.3, -0.25, 1.0), (0.18, 0.14, 0.4), DWOOD, 0.02)  # borsa dei dardi
    # balestra lungo l'avambraccio destro: alzando il braccio in avanti punta al bersaglio
    h = hand_pos("R")
    with hand("R"):
        box((h[0] + 0.12, h[1], h[2] - 0.35), (0.1, 0.1, 0.9), WOOD, 0.02)
        beam((h[0] + 0.12 - 0.45, h[1] + 0.12, h[2] - 0.72), (h[0] + 0.12 + 0.45, h[1] + 0.12, h[2] - 0.72), 0.07, DWOOD)
        beam((h[0] + 0.12 - 0.45, h[1] + 0.12, h[2] - 0.72), (h[0] + 0.12, h[1] + 0.1, h[2] - 0.3), 0.02, WHITE)
        beam((h[0] + 0.12 + 0.45, h[1] + 0.12, h[2] - 0.72), (h[0] + 0.12, h[1] + 0.1, h[2] - 0.3), 0.02, WHITE)


def g_speciale():
    """Campione: armatura dorata, mantello di squadra, stendardo nella sinistra e spada."""
    human(GOLD, sleeves=DSTEEL, trousers=DSTEEL, boots=(0.3, 0.3, 0.34), belt=DARK)
    with body():
        mi.helmet((0, 0, 1.87), GOLD, BLUE, True, 0.62)
        box((0, -0.3, 1.0), (0.6, 0.06, 1.0), BLUE, 0)  # mantello
    h = hand_pos("L")
    with hand("L"):
        beam((h[0], h[1], h[2] - 0.7), (h[0], h[1], h[2] + 2.5), 0.07, WOOD)
        poly([(0, 0), (0.9, 0.0), (0.9, -0.8), (0.45, -1.05), (0, -0.8)], 0.04, BLUE, 0.0, "XZ", (h[0], h[1], h[2] + 2.45))
    sword_r(0.7)


UNITS = {
    "FanteriaLeggera": g_fanteria_leggera, "Arcieri": g_arcieri, "FanteriaPesante": g_fanteria_pesante,
    "Picchieri": g_picchieri, "Balestrieri": g_balestrieri, "Speciale": g_speciale,
}
