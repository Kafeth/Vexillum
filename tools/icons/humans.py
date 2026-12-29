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
    # la figura guarda +Y con Z in alto: la sua destra è +X
    return -1.0 if s == "L" else 1.0


def hand_pos(s):
    return (sx(s) * ELB_X, 0.02, 0.82)


def hand(s):
    """Oggetti tenuti in mano: seguono spalla e gomito di quel lato."""
    return part(FORE[s], (sx(s) * SHO_X, 0, SHO_Z), (sx(s) * ELB_X, 0, ELB_Z))


def body():
    return part(BODY, WAIST)


def shade(c, k):
    return tuple(min(1.0, v * k) for v in c)


def human(tunic, sleeves=None, trousers=DWOOD, boots=BOOT, skin=SKIN, belt=LEATHER, skirt=True, hair=HAIR, face=True, legs=True,
          trim=None, quilt=None, mail=False, beard=None, gloves=None, greaves=None, cuffs=None, pouch=True):
    """Figura con dettagli: stivali con risvolto e suola, gambali, orlo e collo della tunica bordati, trapuntatura o maglia
    di ferro sul busto, cintura con fibbia e borsa, maniche con polsini, mani con pollice, orecchie, sopracciglia, bocca, barba."""
    sleeves = sleeves or tunic
    trim = trim or shade(tunic, 0.62)
    cuffs = cuffs or trim
    for s in ("LR" if legs else ""):
        x = sx(s) * HIP_X
        hip, knee = (x, 0, HIP_Z), (x, 0.02, KNEE_Z)
        with part(THIGH[s], hip):
            beam((x, 0, HIP_Z + 0.04), knee, 0.25, trousers, 10)
        with part(SHIN[s], hip, knee):
            sphere(knee, 0.12, trousers)
            beam(knee, (x, 0.01, 0.4), 0.2, trousers, 10)
            cyl((x, 0.01, 0.24), 0.115, 0.34, boots, 12, r2=0.125)                 # gambale dello stivale
            cyl((x, 0.01, 0.43), 0.135, 0.07, shade(boots, 1.35), 12)              # risvolto
            box((x, 0.08, 0.07), (0.18, 0.36, 0.12), boots, 0.03)                  # piede
            sphere((x, 0.24, 0.08), 0.09, boots, (1, 1, 0.75))                     # punta
            box((x, 0.08, 0.008), (0.19, 0.38, 0.03), DARK, 0)                     # suola
            if greaves:
                box((x, 0.12, 0.42), (0.13, 0.05, 0.36), greaves, 0.02, rough=0.3, metal=0.8)
                sphere((x, 0.1, KNEE_Z), 0.1, greaves, (1, 0.7, 1), 0.3, 0.8)     # ginocchiera
    with body():
        # cintura con fibbia, borsa e coltello
        cyl((0, 0, HIP_Z), 0.275, 0.12, belt, 16)
        box((0, 0.275, HIP_Z), (0.12, 0.03, 0.1), GOLD, 0, rough=0.35, metal=0.8)
        box((0, 0.29, HIP_Z), (0.05, 0.02, 0.05), belt, 0)
        if pouch:
            box((sx("L") * 0.2, 0.16, HIP_Z - 0.13), (0.13, 0.09, 0.15), shade(belt, 1.2), 0.03)
            box((sx("L") * 0.2, 0.21, HIP_Z - 0.06), (0.13, 0.02, 0.05), shade(belt, 0.8), 0)
        if skirt:
            cyl((0, 0, 0.84), 0.345, 0.3, tunic, 16, r2=0.285)
            cyl((0, 0, 0.705), 0.35, 0.05, trim, 16)                               # orlo bordato
            box((0, 0.33, 0.8), (0.03, 0.03, 0.22), trim, 0)                       # spacco davanti
        cyl((0, 0, 1.28), 0.255, 0.46, tunic, 16, r2=0.32)
        sphere((0, 0, 1.5), 0.33, tunic, (1, 0.78, 0.3))
        if quilt:  # trapuntatura orizzontale
            for i in range(4):
                z = 1.1 + i * 0.1
                cyl((0, 0, z), 0.265 + 0.017 * i, 0.018, quilt, 16)
            box((0, 0.3, 1.3), (0.02, 0.02, 0.4), quilt, 0)
        if mail:   # maglia di ferro: anelli a fasce sfalsate
            for i in range(6):
                z = 0.98 + i * 0.09
                cyl((0, 0, z), 0.262 + 0.011 * i, 0.03, shade(mail, 0.75 if i % 2 else 1.15), 16, rough=0.4, metal=0.8)
        # collo della tunica e allacciatura
        cyl((0, 0, 1.6), 0.15, 0.06, trim, 14)
        box((0, 0.27, 1.5), (0.035, 0.03, 0.16), trim, 0)
        cyl((0, 0, 1.66), 0.085, 0.16, skin, 10)
        if face:
            sphere((0, 0, 1.83), 0.2, skin, (0.95, 1.0, 1.1))
            for ex in (-1, 1):
                sphere((ex * 0.19, -0.01, 1.82), 0.05, shade(skin, 0.92), (0.5, 0.9, 1.2))   # orecchie
                box((ex * 0.07, 0.178, 1.865), (0.055, 0.02, 0.035), WHITE, 0)             # occhi
                box((ex * 0.07, 0.188, 1.865), (0.025, 0.015, 0.03), DARK, 0)
                box((ex * 0.07, 0.185, 1.905), (0.065, 0.015, 0.015), hair or (0.3, 0.22, 0.15), 0, rot=(0, ex * 0.15, 0))  # sopracciglia
            box((0, 0.205, 1.81), (0.055, 0.07, 0.1), shade(skin, 0.95), 0.01)             # naso
            box((0, 0.185, 1.745), (0.08, 0.02, 0.018), (0.55, 0.25, 0.22), 0)              # bocca
            if beard:
                sphere((0, 0.06, 1.715), 0.13, beard, (1.15, 0.8, 0.7))                     # barba corta sul mento
                box((0, 0.19, 1.77), (0.12, 0.02, 0.02), beard, 0.005)                      # baffi
            if hair:
                sphere((0, -0.03, 1.9), 0.21, hair, (1, 1, 0.78))
                box((0, 0.13, 1.975), (0.26, 0.08, 0.04), hair, 0.015)                      # frangia
                sphere((0, -0.1, 1.78), 0.17, hair, (1.05, 0.8, 0.9))                       # nuca
    for s in "LR":
        sho, elb = (sx(s) * SHO_X, 0, SHO_Z), (sx(s) * ELB_X, 0, ELB_Z)
        wx = sx(s) * ELB_X
        with part(UPPER[s], sho):
            sphere(sho, 0.125, sleeves)
            beam(sho, elb, 0.17, sleeves, 10)
            cyl((sx(s) * (SHO_X + 0.01), 0, SHO_Z - 0.12), 0.1, 0.025, shade(sleeves, 0.75), 10)   # cucitura
        with hand(s):
            sphere(elb, 0.092, sleeves)
            beam(elb, (wx, 0.01, 0.98), 0.155, sleeves, 10)
            cyl((wx, 0.01, 0.95), 0.085, 0.07, cuffs, 10)                                 # polsino
            g = gloves or skin
            box((wx, 0.025, 0.85), (0.1, 0.13, 0.15), g, 0.03)                             # mano
            sphere((wx, 0.1, 0.87), 0.04, g, (1, 1.4, 1))                                  # pollice
            if gloves:
                cyl((wx, 0.01, 0.92), 0.1, 0.08, shade(gloves, 0.85), 10, r2=0.085, rough=0.35, metal=0.6)


def sword_r(s=0.62):
    """Spada nella mano destra, a riposo con la punta in basso e un po' in avanti, lungo la gamba;
    alzando il braccio in guardia la lama si porta in avanti, sopra la testa nel caricare il fendente.
    La lama è girata di taglio: il filo va verso il nemico, il piatto verso i lati."""
    h = hand_pos("R")
    a = 0.35
    d = (0.0, math.sin(a), -math.cos(a))
    with hand("R"):
        objs = mi.sword((0, 0, 0), s, rot=(0, 0, PI / 2))
        group(objs, (h[0], h[1] + 0.15 * d[1], h[2] + 0.15 * d[2]), (-(PI - a), 0, 0))


# Lo scudo è legato all'avambraccio sinistro, sul lato esterno: la faccia con l'emblema guarda di lato (un po' in avanti)
# e la sua lunghezza segue l'avambraccio. È costruito inclinato all'indietro di SHIELD_TILT, così quando la posa alza
# l'avambraccio in guardia (spalla + gomito = -SHIELD_TILT) resta dritto con la punta in basso.
SHIELD_TILT = 1.0
SHIELD_OUT = PI / 2 - 0.35  # quanto la faccia guarda di lato invece che in avanti


def _shield_at(objs, at, tilt):
    group(objs, at, (-tilt, 0, 0))


def kite_l(s, col, tilt=SHIELD_TILT, at=None):
    at = at or (sx("L") * (ELB_X + 0.1), 0.02, 1.0)
    with hand("L"):
        _shield_at(mi.kite_shield((0, 0, 0), s, col, rot=(0, 0, -sx("L") * SHIELD_OUT)), at, tilt)


def round_l(r, col, tilt=SHIELD_TILT, at=None):
    at = at or (sx("L") * (ELB_X + 0.1), 0.02, 1.0)
    with hand("L"):
        _shield_at(mi.round_shield((0, 0, 0), r, col, rot=(-PI / 2, 0, -sx("L") * SHIELD_OUT)), at, tilt)


# ───────────── Pezzi d'equipaggiamento ─────────────

def pauldrons(col, metal=0.8):
    """Spallacci a lamine sovrapposte."""
    for s in "LR":
        sho = (sx(s) * SHO_X, 0, SHO_Z)
        with part(UPPER[s], sho):
            sphere((sho[0] + sx(s) * 0.03, 0, SHO_Z + 0.02), 0.17, col, (1, 1.05, 0.8), 0.3, metal)
            for i in range(2):
                cyl((sho[0] + sx(s) * 0.04, 0, SHO_Z - 0.1 - i * 0.07), 0.15 - i * 0.012, 0.05, shade(col, 0.85 - 0.08 * i), 12, rough=0.3, metal=metal)


def scabbard(col=LEATHER, tip=STEEL):
    """Fodero vuoto appeso al fianco sinistro (la spada è in mano) o pugnale."""
    with body():
        x = sx("L") * 0.3
        beam((x, 0.06, HIP_Z - 0.02), (x + sx("L") * 0.06, -0.12, 0.42), 0.075, col, 8)
        cone((x + sx("L") * 0.065, -0.13, 0.39), 0.045, 0.07, tip, 8, rot=(PI - 0.4, 0, 0), metal=0.8)
        box((x, 0.07, HIP_Z), (0.09, 0.09, 0.06), shade(col, 0.7), 0)


def great_helm(col, plume=None, crown=None):
    """Elmo a secchio: fessura per gli occhi, fori di respirazione, croce di rinforzo sul davanti."""
    with body():
        cyl((0, 0, 1.86), 0.235, 0.36, col, 16, r2=0.22, rough=0.3, metal=0.85)
        sphere((0, 0, 2.03), 0.22, col, (1, 1, 0.45), 0.3, 0.85)
        box((0, 0.225, 1.88), (0.34, 0.03, 0.035), DARK, 0)                             # fessura degli occhi
        box((0, 0.232, 1.82), (0.05, 0.02, 0.2), shade(col, 0.8), 0, rough=0.3, metal=0.85)
        for i in range(3):
            for ex in (-1, 1):
                box((ex * 0.1, 0.225, 1.78 - i * 0.045), (0.025, 0.02, 0.02), DARK, 0)  # fori
        cyl((0, 0, 1.69), 0.245, 0.04, shade(col, 0.75), 16, rough=0.3, metal=0.85)
        if plume:
            sphere((0, -0.04, 2.17), 0.13, plume, (0.6, 1.6, 0.9))
        if crown:
            cyl((0, 0, 2.1), 0.2, 0.07, crown, 16, rough=0.3, metal=0.9)
            for i in range(6):
                a = i * PI / 3
                cone((math.cos(a) * 0.19, math.sin(a) * 0.19, 2.17), 0.04, 0.09, crown, 4, rough=0.3, metal=0.9)


def kettle_hat(col):
    """Cappello di ferro a tesa larga."""
    with body():
        sphere((0, 0, 1.92), 0.22, col, (1, 1, 0.72), 0.35, 0.8)
        cyl((0, 0, 1.9), 0.35, 0.03, col, 18, r2=0.3, rough=0.35, metal=0.8)
        cyl((0, 0, 1.885), 0.36, 0.015, shade(col, 0.7), 18, rough=0.35, metal=0.8)
        beam((-0.17, 0.08, 1.88), (-0.12, 0.12, 1.72), 0.02, LEATHER, 4)                  # sottogola
        beam((0.17, 0.08, 1.88), (0.12, 0.12, 1.72), 0.02, LEATHER, 4)


def rivets(col, rows, cols, z0, dz, ry=0.3):
    with body():
        for i in range(rows):
            for j in range(cols):
                a = (j - (cols - 1) / 2) * 0.32
                r = 0.28 + 0.01 * i
                sphere((math.sin(a) * r, math.cos(a) * r, z0 + i * dz), 0.018, col, (1, 1, 1), 0.35, 0.8)


def surcoat(col, emblem=GOLD, cross=True):
    """Sopravveste senza maniche davanti e dietro, con l'emblema."""
    with body():
        for y, sgn in ((0.3, 1), (-0.3, -1)):
            box((0, y, 1.08), (0.4, 0.04, 0.78), col, 0.01)
            box((0, y + sgn * 0.005, 0.69), (0.42, 0.04, 0.04), shade(col, 0.65), 0)
        if cross:
            box((0, 0.325, 1.2), (0.07, 0.02, 0.36), emblem, 0)
            box((0, 0.325, 1.27), (0.24, 0.02, 0.07), emblem, 0)


# ───────────── Fanti ─────────────

def g_fanteria_leggera():
    """Fanti di scorta: giaco imbottito nel colore di squadra, berretto di cuoio, scudo tondo e spada corta."""
    human(BLUE, sleeves=(0.62, 0.48, 0.32), trousers=(0.38, 0.33, 0.30), trim=BLUE_D, quilt=BLUE_D,
          cuffs=LEATHER, beard=HAIR, gloves=(0.45, 0.32, 0.2))
    with body():
        sphere((0, -0.02, 1.93), 0.215, (0.48, 0.34, 0.2), (1, 1, 0.62))
        cyl((0, 0, 1.88), 0.225, 0.05, LEATHER, 14)
        sphere((0, -0.02, 2.06), 0.035, LEATHER)
    scabbard()
    round_l(0.42, BLUE)
    sword_r(0.6)


def g_arcieri():
    """Arcieri: cappuccio, faretra sulla schiena con le penne bianche, bracciale di cuoio, arco nella sinistra."""
    green, dgreen = (0.24, 0.50, 0.28), (0.17, 0.38, 0.21)
    human(BLUE, sleeves=green, trousers=(0.36, 0.30, 0.22), hair=None, trim=BLUE_D, cuffs=dgreen, beard=(0.4, 0.28, 0.16))
    with body():
        sphere((0, -0.03, 1.86), 0.225, dgreen, (1, 1.05, 1.08))
        cone((0, -0.24, 1.86), 0.12, 0.3, dgreen, 8, rot=(1.9, 0, 0))
        cyl((0, 0.06, 1.86), 0.2, 0.04, shade(dgreen, 0.8), 14, rot=(1.45, 0, 0))   # bordo del cappuccio
        box((0, -0.06, 1.47), (0.62, 0.5, 0.12), dgreen, 0.02)                      # mantellina
        for ex in (-1, 1):
            box((ex * 0.31, -0.06, 1.405), (0.04, 0.5, 0.02), shade(dgreen, 0.75), 0)
        beam((sx("L") * 0.25, 0.26, 1.5), (sx("R") * 0.24, 0.27, 1.02), 0.035, LEATHER, 4)  # tracolla
        q = (0.12, -0.32, 1.32)
        cyl(q, 0.11, 0.7, LEATHER, 10, rot=(0.25, 0, -0.3))
        cyl((0.12, -0.37, 1.62), 0.12, 0.05, shade(LEATHER, 0.7), 10, rot=(0.25, 0, -0.3))
        for i in range(5):
            a = (0.04 + i * 0.035, -0.38 - (i % 2) * 0.03, 1.6)
            b = (0.1 + i * 0.04, -0.46 - (i % 2) * 0.03, 1.92)
            beam(a, b, 0.02, WOOD, 4)
            box(b, (0.05, 0.015, 0.1), WHITE if i % 2 else RED, 0, rot=(0.35, 0, 0))      # penne
    with hand("L"):
        box((sx("L") * ELB_X, 0.06, 1.02), (0.13, 0.08, 0.16), LEATHER, 0.02)          # bracciale
    h = hand_pos("L")
    with hand("L"):
        # arco tenuto basso e orizzontale, dorso verso terra: alzando il braccio in avanti si raddrizza in verticale
        mi.bow((h[0] + 0.03, h[1] + 0.05, h[2] + 0.42), 0.85, rot=(-PI / 2, PI / 2, 0))


def g_fanteria_pesante():
    """Uomini d'arme: maglia di ferro, sopravveste di squadra con la croce, spallacci, gambiere, guanti, elmo a secchio."""
    human(DSTEEL, sleeves=DSTEEL, trousers=DSTEEL, boots=(0.3, 0.3, 0.34), belt=DARK, mail=STEEL, hair=None, face=False,
          gloves=DSTEEL, greaves=STEEL, trim=DSTEEL, pouch=False)
    surcoat(BLUE)
    pauldrons(STEEL)
    great_helm(STEEL, mi.CREST)
    scabbard(DARK)
    kite_l(0.62, BLUE)
    sword_r(0.68)


def g_picchieri():
    """Picchieri: giaco imbottito, cappello di ferro, barba, guanti di cuoio."""
    human((0.58, 0.46, 0.32), sleeves=BLUE, trousers=DWOOD, quilt=(0.42, 0.32, 0.22), trim=(0.4, 0.3, 0.2),
          beard=(0.32, 0.22, 0.14), gloves=LEATHER, cuffs=BLUE_D)
    kettle_hat(DSTEEL)
    with body():
        box((0, 0.3, 1.25), (0.42, 0.04, 0.42), BLUE, 0.01)
        box((0, 0.305, 1.25), (0.42, 0.04, 0.04), BLUE_D, 0)
    h = hand_pos("R")
    d = (0.0, 0.55, 0.835)  # picca inclinata in avanti
    a = (h[0], h[1] - 0.9 * d[1], h[2] - 0.9 * d[2])
    b = (h[0], h[1] + 3.3 * d[1], h[2] + 3.3 * d[2])
    with hand("R"):
        beam(a, b, 0.08, WOOD)
        for k in (0.2, 1.4):  # fasciature
            c = (h[0], h[1] + k * d[1], h[2] + k * d[2])
            beam((c[0], c[1] - 0.05 * d[1], c[2] - 0.05 * d[2]), (c[0], c[1] + 0.05 * d[1], c[2] + 0.05 * d[2]), 0.1, LEATHER, 8)
        beam((b[0], b[1] - 0.25 * d[1], b[2] - 0.25 * d[2]), b, 0.1, DSTEEL, 8)        # gorbia
        cone((b[0], b[1] + 0.12, b[2] + 0.18), 0.1, 0.45, STEEL, 8, rot=(-0.58, 0, 0), metal=0.8)


def g_balestrieri():
    """Balestrieri: corazzina a borchie, celata, faretra dei verrettoni, balestra con staffa."""
    human((0.40, 0.32, 0.45), sleeves=BLUE, trousers=DWOOD, trim=(0.28, 0.22, 0.32), cuffs=BLUE_D, beard=HAIR, gloves=LEATHER)
    rivets(GOLD, 4, 5, 1.08, 0.11)
    with body():
        sphere((0, -0.03, 1.9), 0.225, DSTEEL, (1, 1.15, 0.8), 0.35, 0.8)               # celata
        cone((0, -0.27, 1.86), 0.12, 0.2, DSTEEL, 10, rot=(1.75, 0, 0), metal=0.8)
        box((0, 0.2, 1.9), (0.36, 0.03, 0.04), DSTEEL, 0, rough=0.35, metal=0.8)
        box((0.3, -0.25, 1.0), (0.18, 0.14, 0.4), DWOOD, 0.02)  # faretra dei verrettoni
        for i in range(4):
            box((0.26 + i * 0.03, -0.25, 1.24), (0.02, 0.06, 0.08), WHITE, 0)
    # balestra lungo l'avambraccio destro: alzando il braccio in avanti punta al bersaglio
    h = hand_pos("R")
    cx = -sx("R") * 0.12  # verso il corpo
    with hand("R"):
        box((h[0] + cx, h[1], h[2] - 0.35), (0.1, 0.1, 0.9), WOOD, 0.02)
        box((h[0] + cx, h[1] + 0.06, h[2] - 0.35), (0.03, 0.02, 0.8), DWOOD, 0)            # scanalatura
        beam((h[0] + cx - 0.45, h[1] + 0.12, h[2] - 0.72), (h[0] + cx + 0.45, h[1] + 0.12, h[2] - 0.72), 0.07, DSTEEL)
        beam((h[0] + cx - 0.45, h[1] + 0.12, h[2] - 0.72), (h[0] + cx, h[1] + 0.1, h[2] - 0.3), 0.02, WHITE)
        beam((h[0] + cx + 0.45, h[1] + 0.12, h[2] - 0.72), (h[0] + cx, h[1] + 0.1, h[2] - 0.3), 0.02, WHITE)
        beam((h[0] + cx - 0.1, h[1] + 0.05, h[2] - 0.82), (h[0] + cx, h[1] + 0.05, h[2] - 0.95), 0.03, DSTEEL)  # staffa
        beam((h[0] + cx + 0.1, h[1] + 0.05, h[2] - 0.82), (h[0] + cx, h[1] + 0.05, h[2] - 0.95), 0.03, DSTEEL)


def g_speciale():
    """Campione: armatura dorata a piastre, mantello di squadra, elmo coronato, stendardo nella sinistra e spada."""
    human(GOLD, sleeves=DSTEEL, trousers=DSTEEL, boots=(0.3, 0.3, 0.34), belt=DARK, mail=DSTEEL, hair=None, face=False,
          gloves=GOLD, greaves=GOLD, trim=(0.75, 0.55, 0.12), pouch=False)
    with body():
        sphere((0, 0.04, 1.3), 0.3, GOLD, (1, 0.8, 1.15), 0.3, 0.9)                     # pettorale
        box((0, 0.29, 1.3), (0.03, 0.03, 0.5), (0.75, 0.55, 0.12), 0, rough=0.3, metal=0.9)
        box((0, -0.3, 1.0), (0.6, 0.06, 1.0), BLUE, 0.01)  # mantello
        box((0, -0.305, 0.52), (0.62, 0.06, 0.05), GOLD, 0)
    pauldrons(GOLD, 0.9)
    great_helm(GOLD, BLUE, crown=GOLD)
    h = hand_pos("L")
    with hand("L"):
        beam((h[0], h[1], h[2] - 0.7), (h[0], h[1], h[2] + 2.5), 0.07, WOOD)
        cone((h[0], h[1], h[2] + 2.55), 0.06, 0.18, GOLD, 8, metal=0.9)
        poly([(0, 0), (0.9, 0.0), (0.9, -0.8), (0.45, -1.05), (0, -0.8)], 0.04, BLUE, 0.0, "XZ", (h[0], h[1], h[2] + 2.45))
        box((h[0] + 0.45, h[1], h[2] + 2.0), (0.1, 0.05, 0.36), GOLD, 0)
        box((h[0] + 0.45, h[1], h[2] + 2.07), (0.3, 0.05, 0.08), GOLD, 0)
    sword_r(0.7)


# ───────────── Spostare una figura costruita all'origine ─────────────

def split_heads():
    """Stacca le teste: gli oggetti del busto (parte 14) il cui centro sta sopra il collo e vicino all'asse del corpo
    (viso, capelli, elmi, cappucci, berretti) diventano la parte 26, che gira e china attorno al collo."""
    import bpy
    from mathutils import Vector
    bpy.context.view_layer.update()
    n = 0
    for o in bpy.data.objects:
        if o.type != "MESH" or o.get("part") != BODY or "pivot_w" not in o:
            continue
        w = Vector(o["pivot_w"])
        c = sum((o.matrix_world @ Vector(b) for b in o.bound_box), Vector()) / 8.0
        if c.z - w.z > 0.585 and math.hypot(c.x - w.x, c.y - w.y) < 0.3:
            neck = [w.x, w.y, w.z + 0.57]
            o["part"] = HEAD
            o["pivot"] = list(o.matrix_world.inverted() @ Vector(neck))
            o["pivot2"] = list(o["pivot"])
            o["pivot_w"] = neck
            o["pivot2_w"] = list(neck)
            n += 1
    return n


def shift(objs, off):
    """Sposta gli oggetti di una figura (cavaliere sulla sella, serventi dietro la macchina) insieme ai loro perni fissi."""
    group(objs, off)
    for o in objs:
        for k in ("pivot_w", "pivot2_w"):
            if k in o.keys():
                v = list(o[k])
                o[k] = [v[0] + off[0], v[1] + off[1], v[2] + off[2]]


# ───────────── Cavalli e cavalieri ─────────────

# zampe: anteriore sinistra, anteriore destra, posteriore sinistra, posteriore destra
H_UP = {"FL": 17, "FR": 18, "BL": 19, "BR": 20}
H_LOW = {"FL": 21, "FR": 22, "BL": 23, "BR": 24}
NECK = 25
HEAD = 26   # testa dei fanti e dei cavalieri (riassegnata all'esportazione: tutto ciò che sta sopra il collo)
TAIL = 27   # coda del cavallo
SEAT = (0.0, -0.1, 0.74)  # spostamento del cavaliere costruito a terra: anche sulla sella


_BLOB = [0]


def blob(balls, col, res=0.06, rough=0.75, ratio=0.35, flat=(1, 1, 1)):
    """Forma organica da metaball (sfere che si fondono), convertita in mesh e alleggerita.
    balls: (centro, raggio) oppure (centro, raggio, (sx, sy, sz))."""
    import bpy
    _BLOB[0] += 1
    name = "blob%03d" % _BLOB[0]
    mb = bpy.data.metaballs.new(name)
    mb.resolution = res
    mb.render_resolution = res
    mb.threshold = 0.6
    ob = bpy.data.objects.new(name, mb)
    bpy.context.collection.objects.link(ob)
    for b in balls:
        c, r = b[0], b[1]
        sc = b[2] if len(b) > 2 else flat
        el = mb.elements.new(type="ELLIPSOID")
        el.co = c
        el.radius = r
        el.size_x, el.size_y, el.size_z = sc
        el.stiffness = 2.0
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob)
    bpy.data.metaballs.remove(mb)
    o = bpy.data.objects.new(name + "m", me)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    if ratio and ratio < 1:
        md = o.modifiers.new("d", "DECIMATE")
        md.ratio = ratio
        o.select_set(True)
        bpy.ops.object.modifier_apply(modifier="d")
        o.select_set(False)
    return lib._fin(o, col, 0, True, rough, 0)


def tube(pts, step=0.06):
    """Catena di sfere lungo una spezzata: pts = [(punto, raggio), ...], raggio interpolato."""
    out = []
    for (a, ra), (b, rb) in zip(pts, pts[1:]):
        d = math.dist(a, b)
        n = max(1, int(d / step))
        for i in range(n):
            f = i / n
            out.append((tuple(a[k] + (b[k] - a[k]) * f for k in range(3)), ra + (rb - ra) * f))
    out.append(pts[-1])
    return out


def horse(col=(0.55, 0.36, 0.22), mane=DWOOD, barding=None, sock=None, chanfron=None):
    """Cavallo modellato con forme organiche (metaball): groppa tonda, garrese, petto, ventre, collo arcuato
    e testa lunga; zampe articolate (spalla o anca, ginocchio o garretto, nodello, zoccolo) e collo che annuisce."""
    dark = shade(col, 0.8)
    fx = (0.8, 1, 1)
    # tronco: dalla groppa al petto, più stretto che alto; garrese, groppa doppia e petto
    body = [(c, r, fx) for c, r in tube([((0, -0.92, 1.5), 0.3), ((0, -0.62, 1.47), 0.4), ((0, -0.2, 1.4), 0.4),
                                          ((0, 0.25, 1.4), 0.4), ((0, 0.62, 1.45), 0.4), ((0, 0.86, 1.42), 0.3)], 0.08)]
    body += [((0, 0.5, 1.72), 0.16, (0.7, 1.6, 1)), ((0.13, -0.72, 1.58), 0.28), ((-0.13, -0.72, 1.58), 0.28),
             ((0, 0.92, 1.25), 0.26, (1.0, 0.9, 1.1)), ((0, 0.0, 1.16), 0.3, (0.9, 1.8, 0.7))]
    blob(body, col, ratio=0.5)
    for key, x, y in (("FL", 0.22, 0.66), ("FR", -0.22, 0.66), ("BL", 0.22, -0.74), ("BR", -0.22, -0.74)):
        front = key[0] == "F"
        lc = sock or col
        if front:
            top, knee = (x, y, 1.2), (x, y + 0.04, 0.6)
            up = tube([((x, y, 1.32), 0.15), ((x, y + 0.02, 1.0), 0.14), ((x, y + 0.04, 0.64), 0.09)])
        else:
            top, knee = (x, y, 1.2), (x, y - 0.12, 0.6)
            up = tube([((x, y + 0.04, 1.36), 0.2), ((x, y - 0.06, 1.05), 0.19), ((x, y - 0.14, 0.75), 0.11), ((x, y - 0.12, 0.62), 0.095)])
        with part(H_UP[key], top):
            blob([(c, r, (0.85, 1, 1)) for c, r in up], col, ratio=0.35)
        with part(H_LOW[key], top, knee):
            fy = knee[1] + (0.0 if front else 0.04)
            low = tube([(knee, 0.095), ((x, fy, 0.3), 0.075), ((x, fy + 0.01, 0.2), 0.09), ((x, fy + 0.05, 0.12), 0.075)])
            blob(low, lc, ratio=0.4)
            cyl((x, fy + 0.06, 0.06), 0.105, 0.12, (0.16, 0.13, 0.11), 12, r2=0.09)          # zoccolo
            cyl((x, fy + 0.04, 0.16), 0.11, 0.05, shade(mane, 1.3), 10)                   # ciuffo
    with part(NECK, (0, 0.85, 1.45)):
        neck = tube([((0, 0.82, 1.52), 0.32), ((0, 1.05, 1.86), 0.25), ((0, 1.25, 2.15), 0.2), ((0, 1.4, 2.33), 0.17)], 0.06)
        head = tube([((0, 1.44, 2.38), 0.17), ((0, 1.6, 2.26), 0.16), ((0, 1.8, 2.08), 0.13), ((0, 1.93, 1.98), 0.115)], 0.05)
        blob([(c, r, (0.62, 1, 1)) for c, r in neck] + [(c, r, (0.72, 1, 1)) for c, r in head] +
             [((0, 1.5, 2.22), 0.18, (0.8, 1, 0.9)), ((0, 1.92, 1.93), 0.1, (0.9, 1, 0.8))], col, ratio=0.35)
        for ex in (-1, 1):
            box((ex * 0.115, 1.53, 2.36), (0.03, 0.07, 0.05), DARK, 0)                  # occhi
            box((ex * 0.118, 1.54, 2.37), (0.03, 0.02, 0.02), WHITE, 0)
            cone((ex * 0.07, 1.4, 2.56), 0.05, 0.2, col, 6, rot=(-0.25, ex * 0.2, 0))   # orecchie
            sphere((ex * 0.05, 2.0, 1.97), 0.028, DARK)                                 # narici
            cyl((ex * 0.1, 1.86, 1.98), 0.035, 0.02, DSTEEL, 8, rot=(0, PI / 2, 0), metal=0.8)  # anelli del morso
            beam((ex * 0.11, 1.42, 2.46), (ex * 0.1, 1.86, 1.98), 0.02, LEATHER, 4)    # montanti della briglia
        cyl((0, 1.8, 2.06), 0.13, 0.035, LEATHER, 12, rot=(1.0, 0, 0))                 # capezzina
        beam((-0.12, 1.43, 2.47), (0.12, 1.43, 2.47), 0.022, LEATHER, 4)              # frontale
        for i in range(8):                                                           # criniera a ciocche sul crine
            f = i / 7
            c = (0.03 * (1 if i % 2 else -1), 0.82 + 0.6 * f, 1.86 + 0.6 * f)
            box(c, (0.06, 0.1, 0.22), shade(mane, 1.0 + 0.15 * (i % 2)), 0.02, rot=(-0.7, 0, 0.1 * (1 if i % 2 else -1)))
        box((0, 1.5, 2.5), (0.05, 0.1, 0.14), mane, 0.02, rot=(0.6, 0, 0))           # ciuffo
        beam((0.15, 1.86, 1.98), (0.18, 0.95, 1.85), 0.022, LEATHER)  # redini
        beam((-0.15, 1.86, 1.98), (-0.18, 0.95, 1.85), 0.022, LEATHER)
        if chanfron:  # testiera d'acciaio
            blob([(c, r * 1.08, (0.78, 1, 0.75)) for c, r in tube([((0, 1.48, 2.43), 0.15), ((0, 1.85, 2.13), 0.1)], 0.05)],
                 chanfron, rough=0.3, ratio=0.4)
            cone((0, 1.47, 2.62), 0.035, 0.18, chanfron, 6, metal=0.8)
    tail = tube([((0, -1.08, 1.6), 0.09), ((0, -1.24, 1.42), 0.12), ((0, -1.32, 1.05), 0.11), ((0, -1.3, 0.7), 0.07)], 0.05)
    with part(TAIL, (0, -1.04, 1.62)):
        blob([(c, r, (0.7, 0.9, 1)) for c, r in tail], mane, ratio=0.4)
    # sella con arcione e paletta, sottosella, sottopancia e pettorale
    cloth = barding or (0.42, 0.14, 0.11)
    box((0, -0.05, 1.82), (0.62, 0.78, 0.04), cloth, 0.02)
    for ex in (-1, 1):
        box((ex * 0.34, -0.05, 1.66), (0.035, 0.74, 0.3), cloth, 0.01, rot=(0, ex * 0.3, 0))
        box((ex * 0.385, -0.05, 1.515), (0.04, 0.76, 0.035), GOLD, 0, rot=(0, ex * 0.3, 0))
    box((0, -0.05, 1.86), (0.52, 0.66, 0.08), LEATHER, 0.03)
    box((0, 0.24, 1.95), (0.38, 0.08, 0.16), shade(LEATHER, 0.85), 0.03)                # arcione
    box((0, -0.36, 1.98), (0.46, 0.08, 0.2), shade(LEATHER, 0.85), 0.03)                # paletta
    beam((0.3, 0.3, 1.7), (0.0, 1.0, 1.38), 0.03, LEATHER, 4)                          # pettorale
    beam((-0.3, 0.3, 1.7), (0.0, 1.0, 1.38), 0.03, LEATHER, 4)
    if barding:  # gualdrappa di stoffa che avvolge il corpo e ricade a balze fin sopra le ginocchia
        blob([(c, r + 0.09, (s[0] * 1.15, s[1], s[2])) for c, r, *s0 in body for s in [s0[0] if s0 else fx]], barding, ratio=0.35, rough=0.85)
        import bpy
        bpy.ops.mesh.primitive_cone_add(vertices=28, radius1=0.62, radius2=0.5, depth=0.62, location=(0, -0.03, 1.1))
        sk = bpy.context.active_object
        sk.scale = (0.85, 1.95, 1)
        bpy.ops.object.transform_apply(scale=True)
        lib._fin(sk, barding, 0, True, 0.85)
        bpy.ops.mesh.primitive_cone_add(vertices=28, radius1=0.635, radius2=0.625, depth=0.05, location=(0, -0.03, 0.8))
        hm = bpy.context.active_object
        hm.scale = (0.85, 1.95, 1)
        bpy.ops.object.transform_apply(scale=True)
        lib._fin(hm, GOLD, 0, True, 0.4)
        for ex in (-1, 1):  # croce dorata sui fianchi
            box((ex * 0.5, -0.05, 1.12), (0.03, 0.1, 0.42), GOLD, 0, rot=(0, -ex * 0.2, 0))
            box((ex * 0.49, -0.05, 1.2), (0.03, 0.36, 0.1), GOLD, 0, rot=(0, -ex * 0.2, 0))


def rider(tunic, sleeves=None, trousers=DWOOD, boots=BOOT, hair=HAIR, head=None, left=None, right=None, greaves=None, **kw):
    """Cavaliere: busto e braccia articolati, gambe a cavalcioni ferme; costruito a terra e poi messo in sella."""
    with Rec() as r:
        human(tunic, sleeves, trousers, boots, hair=hair, skirt=False, legs=False, **kw)
        for s in "LR":
            x = sx(s)
            beam((x * 0.14, 0.05, 1.0), (x * 0.4, 0.42, 0.78), 0.24, trousers, 10)
            sphere((x * 0.4, 0.42, 0.78), 0.12, greaves or trousers, (1, 1, 1), 0.4 if greaves else 0.6, 0.8 if greaves else 0)
            beam((x * 0.4, 0.42, 0.7), (x * 0.46, 0.2, 0.25), 0.19, boots, 10)
            cyl((x * 0.42, 0.36, 0.62), 0.13, 0.07, shade(boots, 1.35), 12, rot=(0.45, 0, 0))   # risvolto
            box((x * 0.46, 0.28, 0.2), (0.16, 0.32, 0.11), boots, 0.03)
            box((x * 0.46, 0.28, 0.14), (0.17, 0.34, 0.025), DARK, 0)
            beam((x * 0.5, 0.28, 0.14), (x * 0.45, 0.25, 0.75), 0.025, LEATHER, 4)        # staffile
            cyl((x * 0.47, 0.28, 0.13), 0.1, 0.03, DSTEEL, 10, rot=(0, PI / 2, 0), metal=0.8)  # staffa
            if greaves:
                beam((x * 0.4, 0.47, 0.7), (x * 0.46, 0.26, 0.3), 0.1, greaves, 8)
        if head:
            head()
        if left:
            left()
        if right:
            right()
    shift(r.get(), SEAT)


def lance_r(length=3.4, back=1.2, th=0.08, tip=STEEL, pennant=False):
    """Lancia nella destra, quasi orizzontale a braccio disteso: il gioco la alza a riposo e la abbassa in carica."""
    h = hand_pos("R")
    a0 = -0.1
    d = (0.0, math.cos(a0), math.sin(a0))
    a = (h[0], h[1] - back * d[1], h[2] - back * d[2])
    b = (h[0], h[1] + length * d[1], h[2] + length * d[2])
    with hand("R"):
        beam(a, b, th, WOOD)
        cone((b[0], b[1] + 0.2, b[2] - 0.02), th * 1.4, 0.45, tip, 8, rot=(-PI / 2 - a0, 0, 0))
        cyl((h[0], h[1] + 0.25, h[2] - 0.02), th * 1.6, 0.18, DSTEEL, 8, rot=(-PI / 2 - a0, 0, 0))  # guardamano
        if pennant:
            poly([(0, 0), (0.0, -0.3), (0.55, -0.15)], 0.02, BLUE, 0.0, "YZ" if False else "XZ", (h[0], b[1] - 0.5, b[2] + 0.05))


def _shield_l(kite=True, col=BLUE):
    # a cavallo la sinistra tiene le redini (avambraccio poco alzato): scudo meno inclinato, appeso sul fianco sinistro
    if kite:
        kite_l(0.6, col, 0.5)
    else:
        round_l(0.42, col, 0.5)


def _with_body(f):
    def g():
        with body():
            f()
    return g


def g_cavalleria_pesante():
    horse((0.78, 0.76, 0.72), barding=BLUE)
    def head():
        surcoat(BLUE)
        pauldrons(STEEL)
        great_helm(STEEL, mi.CREST)
    rider(DSTEEL, DSTEEL, DSTEEL, (0.3, 0.3, 0.34), hair=None, face=False, mail=STEEL, gloves=DSTEEL, trim=DSTEEL, pouch=False,
          greaves=STEEL, head=head, left=lambda: _shield_l(True), right=lambda: lance_r(3.6, 1.2, 0.09))


def g_cavalleria_leggera():
    horse((0.62, 0.45, 0.3), sock=(0.85, 0.82, 0.78))
    def head():
        with body():
            sphere((0, -0.02, 1.93), 0.215, BLUE_D, (1, 1, 0.62))
            cyl((0, 0, 1.88), 0.225, 0.05, LEATHER, 12)
    rider(BLUE, (0.62, 0.45, 0.3), (0.35, 0.3, 0.28), head=head, quilt=BLUE_D, trim=BLUE_D, cuffs=LEATHER,
          beard=HAIR, gloves=(0.45, 0.32, 0.2),
          left=lambda: _shield_l(False),
          right=lambda: lance_r(2.6, 0.7, 0.06))


def g_arcieri_a_cavallo():
    horse((0.5, 0.36, 0.26))
    green, dgreen = (0.24, 0.50, 0.28), (0.17, 0.38, 0.21)
    def head():
        with body():
            sphere((0, -0.03, 1.86), 0.225, dgreen, (1, 1.05, 1.08))
            cone((0, -0.24, 1.86), 0.12, 0.3, dgreen, 8, rot=(1.9, 0, 0))
            cyl((0, 0.06, 1.86), 0.2, 0.04, shade(dgreen, 0.8), 14, rot=(1.45, 0, 0))
            box((0, -0.06, 1.47), (0.62, 0.5, 0.12), dgreen, 0.02)
            cyl((0.12, -0.32, 1.32), 0.11, 0.7, LEATHER, 10, rot=(0.25, 0, -0.3))
            for i in range(5):
                a = (0.04 + i * 0.035, -0.38 - (i % 2) * 0.03, 1.6)
                b = (0.1 + i * 0.04, -0.46 - (i % 2) * 0.03, 1.92)
                beam(a, b, 0.02, WOOD, 4)
                box(b, (0.05, 0.015, 0.1), WHITE if i % 2 else RED, 0, rot=(0.35, 0, 0))
    def bow():
        h = hand_pos("L")
        with hand("L"):
            mi.bow((h[0] + 0.03, h[1] + 0.05, h[2] + 0.42), 0.8, rot=(-PI / 2, PI / 2, 0))
    rider(BLUE, green, (0.36, 0.30, 0.22), hair=None, head=head, left=bow, trim=BLUE_D, cuffs=dgreen, beard=(0.4, 0.28, 0.16))


def g_esploratore():
    """Esploratore: cavallo leggero pezzato, cavaliere con cappuccio e mantello del colore di squadra, corno da caccia al
    fianco e un'asta con la fiamma di squadra al posto delle armi (non combatte)."""
    horse((0.74, 0.70, 0.64), mane=(0.32, 0.28, 0.24), sock=(0.92, 0.9, 0.86))
    cloak = (0.30, 0.34, 0.24)
    def head():
        with body():
            sphere((0, -0.04, 1.9), 0.25, BLUE_D, (1.0, 1.05, 1.15))       # cappuccio
            cone((0, -0.24, 1.98), 0.11, 0.3, BLUE_D, 8, rot=(-1.9, 0, 0))  # punta del cappuccio
            box((0, -0.2, 1.32), (0.62, 0.12, 0.72), cloak, 0.03, rot=(0.12, 0, 0))  # mantello sulle spalle
            # corno da caccia a tracolla
            beam((0.24, 0.02, 1.08), (0.3, -0.12, 0.92), 0.06, (0.9, 0.86, 0.74))
            cone((0.3, -0.16, 0.9), 0.07, 0.14, GOLD, 8, rot=(2.4, 0, 0))
            beam((-0.18, 0.12, 1.62), (0.28, 0.0, 1.06), 0.025, LEATHER)  # tracolla
    def staff():
        h = hand_pos("R")
        with hand("R"):
            beam((h[0], h[1] - 0.05, h[2] - 0.7), (h[0], h[1] + 0.05, h[2] + 1.5), 0.05, WOOD)
            poly([(0, 0), (0.0, -0.32), (0.6, -0.16)], 0.02, BLUE, 0.0, "XZ", (h[0], h[1] + 0.05, h[2] + 1.42))
    rider(BLUE, cloak, (0.36, 0.30, 0.22), hair=None, head=head, right=staff)


def g_speciale_cav():
    horse((0.93, 0.91, 0.88), barding=GOLD)
    def head():
        with body():
            sphere((0, 0.04, 1.3), 0.3, GOLD, (1, 0.8, 1.15), 0.3, 0.9)
            box((0, -0.3, 1.1), (0.6, 0.06, 0.9), BLUE, 0.01)
        pauldrons(GOLD, 0.9)
        great_helm(GOLD, BLUE, crown=GOLD)
    rider(GOLD, DSTEEL, DSTEEL, (0.3, 0.3, 0.34), hair=None, face=False, mail=DSTEEL, gloves=GOLD, trim=(0.75, 0.55, 0.12),
          pouch=False, greaves=GOLD, head=head,
          left=lambda: _shield_l(True),
          right=lambda: lance_r(3.6, 1.2, 0.09, GOLD))


# ───────────── Lavoratori ─────────────

def tool_r(kind):
    """Arnese nella destra: il manico esce dal pugno in avanti (a braccio disteso è orizzontale; col gomito piegato
    si porta dritto, come in spalla; alzando il braccio sopra la testa la testa dell'arnese va dietro le spalle)."""
    h = hand_pos("R")
    x, y, z = h[0], h[1] + 0.06, h[2] + 0.02
    with hand("R"):
        if kind == 0:   # martello da carpentiere
            beam((x, y - 0.08, z), (x, y + 0.5, z), 0.05, WOOD, 6)
            box((x, y + 0.5, z), (0.1, 0.1, 0.24), DSTEEL, 0.015, rough=0.4, metal=0.8)
        elif kind == 1:  # ascia da boscaiolo: lama larga verso il basso
            beam((x, y - 0.1, z), (x, y + 0.78, z), 0.055, WOOD, 6)
            box((x, y + 0.72, z - 0.1), (0.04, 0.16, 0.24), STEEL, 0.01, rough=0.35, metal=0.85)
            box((x, y + 0.72, z + 0.03), (0.07, 0.1, 0.07), DSTEEL, 0.01, metal=0.8)
        else:            # piccone: punte in alto e in basso
            beam((x, y - 0.1, z), (x, y + 0.76, z), 0.055, WOOD, 6)
            cone((x, y + 0.74, z + 0.2), 0.04, 0.34, DSTEEL, 6, metal=0.8)
            cone((x, y + 0.74, z - 0.2), 0.04, 0.34, DSTEEL, 6, rot=(PI, 0, 0), metal=0.8)
            box((x, y + 0.74, z), (0.07, 0.08, 0.1), DSTEEL, 0.01, metal=0.8)


def g_lavoratore(kind):
    """Lavoratore: tunica di lana e cappuccio con mantellina del colore di squadra, gerla sulla schiena, arnese in mano."""
    wool = (0.52, 0.41, 0.28)
    human(wool, sleeves=shade(wool, 0.9), trousers=(0.36, 0.3, 0.24), trim=shade(wool, 0.7), cuffs=shade(wool, 0.7),
          beard=HAIR, hair=HAIR, pouch=True)
    with body():
        sphere((0, -0.03, 1.88), 0.225, BLUE, (1, 1.05, 1.0))                     # cappuccio
        cyl((0, 0.07, 1.86), 0.2, 0.04, BLUE_D, 14, rot=(1.45, 0, 0))              # bordo del cappuccio
        cone((0, -0.24, 1.84), 0.1, 0.24, BLUE, 8, rot=(1.9, 0, 0))                # punta
        cyl((0, -0.02, 1.5), 0.38, 0.16, BLUE, 16, r2=0.24)                       # mantellina sulle spalle
        # gerla di vimini con due spallacci
        cyl((0, -0.42, 1.3), 0.22, 0.5, (0.62, 0.5, 0.28), 10, r2=0.26)
        cyl((0, -0.42, 1.55), 0.27, 0.04, (0.45, 0.34, 0.18), 10)
        for ex in (-1, 1):
            beam((ex * 0.14, 0.2, 1.5), (ex * 0.14, -0.3, 1.5), 0.03, LEATHER, 4)
            beam((ex * 0.14, -0.3, 1.1), (ex * 0.14, 0.15, 1.15), 0.03, LEATHER, 4)
        for k in range(3):                                                           # legna nella gerla
            beam((-0.1 + k * 0.1, -0.4, 1.45), (-0.08 + k * 0.08, -0.46, 1.78), 0.05, WOOD, 5)
    tool_r(kind)


# ───────────── Macchine d'assedio con i serventi ─────────────

WHEEL, ARM = 15, 16


def wheel(c, r_, w=0.18, col=DWOOD):
    """Ruota piena di tavole con cerchione di ferro e mozzo, gira attorno al suo asse (parte 15)."""
    ox = 1 if c[0] > 0 else -1
    with part(WHEEL, c):
        cyl(c, r_, w, DSTEEL, 18, rot=(0, PI / 2, 0), rough=0.5, metal=0.6)                     # cerchione
        cyl(c, r_ * 0.9, w + 0.03, shade(WOOD, 0.9), 18, rot=(0, PI / 2, 0), rough=0.85)         # tavole
        for k in (-1, 0, 1):                                                                       # giunti delle tavole
            box((c[0] + ox * (w / 2 + 0.02), c[1] + k * r_ * 0.33, c[2]), (0.012, 0.025, r_ * 1.7), DWOOD, 0)
        for k in (-1, 1):                                                                          # traverse inchiodate
            box((c[0] + ox * (w / 2 + 0.035), c[1], c[2] + k * r_ * 0.45), (0.03, r_ * 1.5, 0.07), DWOOD, 0)
        cyl((c[0] + ox * 0.02, c[1], c[2]), r_ * 0.22, w + 0.12, DSTEEL, 10, rot=(0, PI / 2, 0), metal=0.7)  # mozzo


def timber(a, b, w, h, col, bevel=0.015, rough=0.8):
    """Trave squadrata da a a b (sezione w x h)."""
    from mathutils import Vector
    a = Vector(a); b = Vector(b); d = b - a
    rot = Vector((0, 1, 0)).rotation_difference(d.normalized()).to_euler()
    return box(tuple((a + b) / 2), (w, d.length, h), col, bevel, rot=tuple(rot), rough=rough)


def bands(a, b, fr, w, h, th=0.05):
    """Fasce di ferro attorno a una trave, alle frazioni fr."""
    for f in fr:
        p0 = [a[k] + (b[k] - a[k]) * (f - 0.015) for k in range(3)]
        p1 = [a[k] + (b[k] - a[k]) * (f + 0.015) for k in range(3)]
        timber(p0, p1, w + th, h + th, DSTEEL, 0.005, 0.45)


def crew(off, tunic=(0.55, 0.42, 0.3)):
    """Servente: figura articolata in camicia e berretto, costruita a terra e messa al suo posto."""
    with Rec() as r:
        human(tunic, BLUE, DWOOD)
        with body():
            sphere((0, -0.02, 1.93), 0.215, BLUE_D, (1, 1, 0.62))
    shift(r.get(), off)


def g_ariete():
    """Ariete coperto (gatto): carro di travi su ruote piene, tetto di tavole coperto di pelli, trave ferrata appesa a catene."""
    WL = shade(WOOD, 1.08)
    for sx_ in (-0.95, 0.95):
        for sy in (-1.05, 1.05):
            wheel((sx_, sy, 0.42), 0.42, 0.2)
    for sx_ in (-0.78, 0.78):                                          # longheroni e assale
        timber((sx_, -1.75, 0.62), (sx_, 1.75, 0.62), 0.2, 0.24, DWOOD)
    for sy in (-1.05, 1.05):
        timber((-1.0, sy, 0.42), (1.0, sy, 0.42), 0.1, 0.1, DSTEEL)
    for sy in (-1.6, -0.5, 0.5, 1.6):
        timber((-0.88, sy, 0.66), (0.88, sy, 0.66), 0.16, 0.16, DWOOD)
    for sx_ in (-0.78, 0.78):                                          # ritti, correnti e controventi
        for sy in (-1.5, 0.0, 1.5):
            timber((sx_, sy, 0.7), (sx_, sy, 2.08), 0.17, 0.17, WL)
        timber((sx_, -1.7, 2.1), (sx_, 1.7, 2.1), 0.18, 0.2, WL)
        timber((sx_, -1.5, 0.8), (sx_, 0.0, 1.95), 0.08, 0.1, DWOOD)
        timber((sx_, 1.5, 0.8), (sx_, 0.0, 1.95), 0.08, 0.1, DWOOD)
        for sy in (-1.5, 0.0, 1.5):                                    # chiodi e squadrette
            box((sx_ * 1.07, sy, 1.95), (0.02, 0.2, 0.2), DSTEEL, 0, metal=0.6)
    for sy in (-1.5, 0.0, 1.5):                                        # capriate
        timber((-0.95, sy, 2.12), (0, sy, 2.92), 0.12, 0.14, DWOOD)
        timber((0.95, sy, 2.12), (0, sy, 2.92), 0.12, 0.14, DWOOD)
        timber((-0.78, sy, 2.18), (0.78, sy, 2.18), 0.1, 0.12, DWOOD)
    timber((0, -1.85, 2.95), (0, 1.85, 2.95), 0.14, 0.14, DWOOD)       # colmo
    import random
    rnd = random.Random(7)
    ang = math.atan2(0.8, 0.98)
    ls = math.hypot(0.8, 0.98) + 0.22
    nx, nz = math.sin(ang), math.cos(ang)

    def on_roof(u, off):  # punto sulla falda: u da 0 (colmo) a 1 (gronda), sollevato di off lungo la normale
        x = 0.98 * u + 0.11 * (u - 0.5)
        return x, 2.92 - 0.8 * u - 0.09 * (u - 0.5) + off * nz, off * nx

    for side in (-1, 1):                                               # tavole del tetto
        n = 15
        for i in range(n):
            y = -1.86 + 3.72 * (i + 0.5) / n
            x, z, dx = on_roof(0.5, 0.1)
            box((side * (x + dx), y, z), (ls, 3.72 / n - 0.015, 0.05), shade(WOOD, 0.85 + 0.25 * rnd.random()), 0.006,
                rot=(0, side * ang, 0), rough=0.9)
        # pelli fresche a strisce (colore della squadra) legate con corde
        for k, (y0, y1) in enumerate(((-1.9, -0.75), (-0.85, 0.35), (0.25, 1.35), (1.25, 1.95))):
            col = BLUE if k % 2 == 0 else (0.55, 0.42, 0.3)
            x, z, dx = on_roof(0.42, 0.145)
            box((side * (x + dx), (y0 + y1) / 2, z), (ls * 0.82, y1 - y0, 0.035), col, 0.01, rot=(0, side * ang, 0), rough=0.95)
        for y in (-1.3, 0.0, 1.3):
            x, z, dx = on_roof(0.5, 0.18)
            box((side * (x + dx), y, z), (ls * 0.98, 0.03, 0.05), LEATHER, 0, rot=(0, side * ang, 0))
        for i in range(9):                                             # fiancata di tavole fino a metà altezza
            y = -1.7 + 3.4 * (i + 0.5) / 9
            box((side * 0.9, y, 1.15), (0.05, 3.4 / 9 - 0.02, 0.9), shade(WOOD, 0.8 + 0.25 * rnd.random()), 0.006, rough=0.9)
        timber((side * 0.93, -1.72, 1.58), (side * 0.93, 1.72, 1.58), 0.06, 0.08, DWOOD)
    # trave sospesa: oscilla attorno alle catene (parte 16)
    with part(ARM, (0, 0.3, 6.5)):  # perno alto: la trave va avanti e indietro quasi in piano
        cyl((0, 0.1, 1.15), 0.24, 3.9, DWOOD, 12, rot=(PI / 2, 0, 0), r2=0.2, rough=0.9)
        for y in (-1.5, -0.6, 0.4, 1.3):
            cyl((0, y, 1.15), 0.255, 0.08, DSTEEL, 12, rot=(PI / 2, 0, 0), metal=0.7)
        # testa d'ariete di ferro, con le corna
        cyl((0, 2.15, 1.15), 0.27, 0.4, DSTEEL, 12, rot=(-PI / 2, 0, 0), r2=0.22, rough=0.4, metal=0.85)
        sphere((0, 2.42, 1.15), 0.22, DSTEEL, (0.9, 1.1, 1.0), 0.4, 0.85)
        box((0, 2.6, 1.13), (0.18, 0.12, 0.2), DSTEEL, 0.03, metal=0.85)
        for ex in (-1, 1):
            pts = [(ex * 0.16, 2.25, 1.32), (ex * 0.32, 2.15, 1.28), (ex * 0.38, 2.25, 1.05), (ex * 0.28, 2.42, 0.95)]
            for p0, p1 in zip(pts, pts[1:]):
                beam(p0, p1, 0.09, STEEL, 8, rough=0.35, metal=0.85)
        for y in (-1.1, 0.9):                                          # catene
            for k in range(7):
                z = 1.38 + k * 0.11
                box((0, y, z), (0.05 if k % 2 else 0.02, 0.02 if k % 2 else 0.05, 0.1), DSTEEL, 0, metal=0.7)
            cyl((0, y, 1.15), 0.26, 0.06, DSTEEL, 12, rot=(PI / 2, 0, 0), metal=0.7)
    for y in (-1.1, 0.9):
        timber((-0.15, y, 2.18), (0.15, y, 2.18), 0.12, 0.12, DSTEEL)
    for x in (-0.5, 0.5):
        crew((x, -2.25, 0.0))


def g_mangano():
    """Trabucco a contrappeso: telaio di travi su ruote, due cavalletti controventati, braccio ferrato con cassa di pietre e fionda."""
    WL = shade(WOOD, 1.08)
    for sx_ in (-0.9, 0.9):                                            # base
        timber((sx_, -2.0, 0.5), (sx_, 2.0, 0.5), 0.24, 0.26, DWOOD)
    for sy in (-1.85, -1.0, 0.0, 1.0, 1.85):
        timber((-1.02, sy, 0.56), (1.02, sy, 0.56), 0.18, 0.18, DWOOD)
    for sx_ in (-0.9, 0.9):                                            # cavalletti
        tx = sx_ * 0.82
        timber((sx_, -1.45, 0.62), (tx, 0, 2.62), 0.2, 0.2, WL)
        timber((sx_, 1.45, 0.62), (tx, 0, 2.62), 0.2, 0.2, WL)
        timber((sx_, 0, 0.62), (tx, 0, 2.55), 0.22, 0.22, WL)
        for z, hw in ((1.25, 0.98), (1.95, 0.5)):                      # traverse
            timber((sx_ * (1 - (z - 0.62) / 2.0 * 0.09), -hw, z), (sx_ * (1 - (z - 0.62) / 2.0 * 0.09), hw, z), 0.12, 0.14, DWOOD)
        timber((sx_, -1.85, 0.62), (sx_, -1.0, 1.25), 0.1, 0.1, DWOOD)  # puntoni
        timber((sx_, 1.85, 0.62), (sx_, 1.0, 1.25), 0.1, 0.1, DWOOD)
        box((tx, 0, 2.72), (0.32, 0.36, 0.14), DWOOD, 0.02)
        cyl((sx_ * 0.95, 0, 2.6), 0.08, 0.1, DSTEEL, 10, rot=(0, PI / 2, 0), metal=0.7)
    timber((-0.74, 0, 1.25), (0.74, 0, 1.25), 0.14, 0.14, DWOOD)      # catena tra i cavalletti
    timber((-1.0, 0, 2.6), (1.0, 0, 2.6), 0.09, 0.09, DSTEEL)          # perno del braccio
    # argano dietro, per abbassare il braccio
    for sx_ in (-0.62, 0.62):
        timber((sx_, -1.6, 0.6), (sx_, -1.6, 1.05), 0.1, 0.1, DWOOD)
    cyl((0, -1.6, 1.0), 0.13, 1.2, WOOD, 10, rot=(0, PI / 2, 0))
    for ex in (-0.68, 0.68):
        for k in range(4):
            a = k * PI / 4
            beam((ex, -1.6 + 0.35 * math.cos(a), 1.0 + 0.35 * math.sin(a)), (ex, -1.6 - 0.35 * math.cos(a), 1.0 - 0.35 * math.sin(a)), 0.045, DWOOD, 6)
    timber((0, 0.4, 0.66), (0, 2.0, 0.66), 0.42, 0.06, WOOD)          # scivolo della fionda
    for ex in (-0.2, 0.2):
        timber((ex, 0.4, 0.72), (ex, 2.0, 0.72), 0.04, 0.1, DWOOD)
    # braccio con contrappeso e fionda: ruota attorno all'asse in cima ai cavalletti (parte 16)
    with part(ARM, (0, 0, 2.6)):
        tip, butt = (0, 2.55, 4.6), (0, -1.05, 1.8)
        timber(butt, (0, 0.6, 3.07), 0.26, 0.3, DWOOD)
        timber((0, 0.5, 2.99), tip, 0.18, 0.2, DWOOD)
        bands(butt, tip, (0.06, 0.22, 0.4, 0.55, 0.72, 0.9), 0.24, 0.26)
        # cassa del contrappeso, appesa al perno in fondo al braccio
        cyl(butt, 0.07, 0.6, DSTEEL, 10, rot=(0, PI / 2, 0), metal=0.7)
        for ex in (-0.33, 0.33):
            timber((ex, -1.05, 1.8), (ex, -1.05, 1.25), 0.07, 0.07, DSTEEL)
        box((0, -1.05, 0.95), (0.95, 0.85, 0.62), shade(WOOD, 0.85), 0.02, rough=0.9)
        for z in (0.72, 1.18):
            box((0, -1.05, z), (0.98, 0.88, 0.05), DSTEEL, 0, metal=0.6)
        for ex in (-1, 1):
            for ey in (-1, 1):
                box((ex * 0.47, -1.05 + ey * 0.42, 0.95), (0.05, 0.05, 0.64), DSTEEL, 0, metal=0.6)
        for k in range(7):
            sphere((-0.3 + 0.1 * k, -1.05 + 0.24 * ((k * 3) % 5 - 2) / 2, 1.3), 0.13, STONE if k % 2 else DSTONE, rough=0.95)
        box((0, -1.05, 1.27), (0.88, 0.78, 0.04), DSTONE, 0)
        # stendardo sul braccio e fionda col sasso
        beam(tip, (0.06, 3.0, 2.25), 0.03, LEATHER, 5)
        beam(tip, (-0.06, 2.8, 2.25), 0.03, LEATHER, 5)
        box((0, 2.9, 2.1), (0.3, 0.32, 0.12), LEATHER, 0.03)
        sphere((0, 2.9, 2.2), 0.24, STONE, rough=0.95)
    for sx_ in (-1.12, 1.12):
        wheel((sx_, 1.3, 0.4), 0.4, 0.2)
        wheel((sx_, -1.3, 0.4), 0.4, 0.2)
    crew((1.65, -0.6, 0.0))
    crew((-1.65, -0.6, 0.0))


def g_balista():
    """Carroballista: carro di tavole su quattro ruote; sopra una colonna controventata regge la balista a torsione.
    Testata alta con due matasse di corda ritorta, rondelle e leve di ferro, scudo frontale di bronzo nel colore della
    squadra; bracci curvi ferrati, corda tesa fino all'artiglio del carrello, cremagliere, argano a raggi, dardo impennato."""
    import random
    rnd = random.Random(11)
    WL = shade(WOOD, 1.08)
    ROPE = (0.74, 0.64, 0.45)
    BRONZE = (0.72, 0.5, 0.22)
    # ── carro ──
    for sx_ in (-0.98, 0.98):
        wheel((sx_, -0.85, 0.45), 0.45, 0.2)
        wheel((sx_, 0.85, 0.45), 0.45, 0.2)
    for sy in (-0.85, 0.85):
        timber((-1.1, sy, 0.45), (1.1, sy, 0.45), 0.09, 0.09, DSTEEL)
    for sx_ in (-0.72, 0.72):
        timber((sx_, -1.45, 0.62), (sx_, 1.35, 0.62), 0.16, 0.2, DWOOD)
    for i in range(10):                                               # pianale di tavole
        y = -1.45 + 2.8 * (i + 0.5) / 10
        box((0, y, 0.75), (1.62, 2.8 / 10 - 0.02, 0.05), shade(WOOD, 0.8 + 0.25 * rnd.random()), 0.006, rough=0.9)
    for ex in (-1, 1):                                                # sponde basse
        timber((ex * 0.8, -1.45, 0.86), (ex * 0.8, 1.35, 0.86), 0.06, 0.18, WL)
        for y in (-1.3, -0.3, 0.7):
            timber((ex * 0.8, y, 0.75), (ex * 0.8, y, 0.98), 0.07, 0.07, DWOOD)
    timber((0, -1.45, 0.66), (0, -2.05, 0.5), 0.14, 0.14, DWOOD)       # timone corto
    # rastrelliera con i dardi di scorta e secchio
    for k in range(5):
        y = -0.95 + 0.06 * k
        beam((0.62, y, 0.83 + 0.04 * (k % 2)), (0.62, y + 1.5, 0.83 + 0.04 * (k % 2)), 0.05, DWOOD, 6)
        cone((0.62, y + 1.6, 0.83 + 0.04 * (k % 2)), 0.035, 0.16, STEEL, 6, rot=(-PI / 2, 0, 0), metal=0.8)
    for y in (-0.5, 0.3):
        box((0.62, y, 0.88), (0.18, 0.05, 0.14), LEATHER, 0)
    cyl((-0.55, -1.1, 0.92), 0.13, 0.28, shade(WOOD, 0.9), 10, r2=0.15)
    cyl((-0.55, -1.1, 1.05), 0.155, 0.03, DSTEEL, 10, metal=0.6)
    # colonna con controventi e forcella
    timber((0, 0.2, 0.78), (0, 0.2, 1.14), 0.3, 0.3, WL)
    for ex in (-1, 1):
        timber((ex * 0.62, 0.2, 0.78), (ex * 0.1, 0.2, 1.08), 0.08, 0.09, DWOOD)
        timber((0, 0.2 + ex * 0.75, 0.78), (0, 0.2 + ex * 0.12, 1.08), 0.08, 0.09, DWOOD)
    box((0, 0.2, 1.16), (0.36, 0.36, 0.05), DSTEEL, 0.01, metal=0.6)
    for ex in (-0.15, 0.15):
        timber((ex, 0.2, 1.16), (ex, 0.2, 1.32), 0.05, 0.2, DSTEEL)
    # ── balista: si inclina per mirare e rincula (parte 16) ──
    with part(ARM, (0, 0.2, 1.3)):
        s0, s1 = (0, -1.65, 1.32), (0, 1.95, 1.32)
        timber(s0, s1, 0.24, 0.2, WL)                                    # fusto
        bands(s0, s1, (0.08, 0.3, 0.62, 0.93), 0.24, 0.2)
        for ex in (-1, 1):                                               # cremagliere dentate
            timber((ex * 0.135, -1.5, 1.4), (ex * 0.135, 0.5, 1.4), 0.03, 0.06, DSTEEL)
            for k in range(14):
                box((ex * 0.135, -1.45 + 0.14 * k, 1.44), (0.03, 0.05, 0.03), DSTEEL, 0, metal=0.7)
        # carrello scorrevole con artiglio e scanalatura
        box((0, -0.15, 1.47), (0.2, 1.3, 0.1), shade(WOOD, 0.95), 0.015)
        box((0, -0.15, 1.53), (0.06, 1.3, 0.025), DWOOD, 0)
        box((0, -0.82, 1.53), (0.16, 0.1, 0.12), DSTEEL, 0.02, metal=0.75)
        cone((0, -0.82, 1.62), 0.04, 0.08, DSTEEL, 6, metal=0.75)
        # argano a raggi in fondo
        cyl((0, -1.45, 1.32), 0.1, 0.72, WOOD, 10, rot=(0, PI / 2, 0))
        for ex in (-0.38, 0.38):
            cyl((ex, -1.45, 1.32), 0.12, 0.05, DSTEEL, 10, rot=(0, PI / 2, 0), metal=0.7)
            for k in range(3):
                a = k * PI / 3 + 0.3
                beam((ex, -1.45 + 0.32 * math.cos(a), 1.32 + 0.32 * math.sin(a)),
                     (ex, -1.45 - 0.32 * math.cos(a), 1.32 - 0.32 * math.sin(a)), 0.045, DWOOD, 6)
        # testata: telaio con quattro ritti, due matasse e scudo frontale
        fy = 1.5
        for z in (0.98, 1.86):
            timber((-0.72, fy, z), (0.72, fy, z), 0.26, 0.14, DWOOD)
            for ex in (-1, 1):
                box((ex * 0.73, fy, z), (0.04, 0.28, 0.16), DSTEEL, 0, metal=0.6)
        for ex in (-0.7, -0.16, 0.16, 0.7):
            timber((ex, fy, 0.98), (ex, fy, 1.86), 0.12, 0.22, WL)
        for ex in (-1, 1):
            cx = ex * 0.43
            cyl((cx, fy, 1.42), 0.14, 1.06, ROPE, 12, rough=0.95)                  # matassa
            for k in range(6):
                cyl((cx, fy, 1.08 + 0.135 * k), 0.148, 0.035, shade(ROPE, 0.78), 12, rough=0.95)
            for z, sg in ((1.98, 1), (0.86, -1)):
                cyl((cx, fy, z), 0.19, 0.06, BRONZE, 14, rough=0.35, metal=0.8)        # rondella
                timber((cx - 0.24, fy, z + sg * 0.06), (cx + 0.24, fy, z + sg * 0.06), 0.045, 0.045, DSTEEL)  # leva
                for kk in (-1, 1):
                    cyl((cx + kk * 0.13, fy, z + sg * 0.04), 0.025, 0.05, DSTEEL, 6, metal=0.7)  # caviglie
            # braccio curvo che esce dalla matassa e piega indietro, con la punta ferrata
            pts = [(cx + ex * 0.02, fy, 1.42), (ex * 0.95, 1.33, 1.42), (ex * 1.35, 1.05, 1.42), (ex * 1.6, 0.68, 1.42)]
            for k, (p0, p1) in enumerate(zip(pts, pts[1:])):
                th = 0.13 - 0.025 * k
                timber(p0, p1, th, th * 1.15, DWOOD, 0.01)
                sphere(p1, th * 0.58, DWOOD)
            bands(pts[1], pts[2], (0.1, 0.9), 0.1, 0.11, 0.03)
            cyl(pts[-1], 0.06, 0.18, DSTEEL, 8, metal=0.75)
            beam(pts[-1], (0, -0.82, 1.6), 0.05, ROPE, 6)                              # corda tesa
        # scudo di bronzo dipinto: due ante ai lati del passaggio del dardo, borchie e bordo di ferro
        for ex in (-1, 1):
            box((ex * 0.45, fy + 0.16, 1.42), (0.5, 0.04, 0.82), BLUE, 0.01, rough=0.45)
            box((ex * 0.45, fy + 0.185, 1.42), (0.54, 0.02, 0.06), BRONZE, 0, metal=0.8)
            box((ex * 0.7, fy + 0.185, 1.42), (0.04, 0.02, 0.86), BRONZE, 0, metal=0.8)
            box((ex * 0.2, fy + 0.185, 1.42), (0.03, 0.02, 0.86), BRONZE, 0, metal=0.8)
            for z in (1.12, 1.72):
                for xx in (0.3, 0.6):
                    sphere((ex * xx, fy + 0.19, z), 0.03, BRONZE, rough=0.3, metal=0.85)
        box((0, fy + 0.16, 1.9), (1.44, 0.05, 0.12), BRONZE, 0.01, metal=0.8)       # architrave
        cone((0, fy + 0.16, 2.08), 0.16, 0.24, BRONZE, 4, metal=0.8)                  # puntale
        # dardo impennato sul carrello, punta che sporge dallo scudo
        beam((0, -0.8, 1.6), (0, 2.1, 1.6), 0.075, shade(WOOD, 1.15), 8)
        cone((0, 2.3, 1.6), 0.075, 0.42, STEEL, 8, rot=(-PI / 2, 0, 0), rough=0.3, metal=0.85)
        for k in range(3):
            a = k * 2 * PI / 3 + PI / 2
            box((0.07 * math.cos(a), -0.62, 1.6 + 0.07 * math.sin(a)), (0.004 + 0.08 * abs(math.cos(a)), 0.28,
                0.004 + 0.08 * abs(math.sin(a))), WHITE if k else RED, 0)
    crew((0.0, -2.1, 0.0))
    crew((1.25, -1.35, 0.0))


UNITS = {
    "FanteriaLeggera": g_fanteria_leggera, "Arcieri": g_arcieri, "FanteriaPesante": g_fanteria_pesante,
    "Picchieri": g_picchieri, "Balestrieri": g_balestrieri, "Speciale": g_speciale,
    "CavalleriaPesante": g_cavalleria_pesante, "CavalleriaLeggera": g_cavalleria_leggera,
    "ArcieriACavallo": g_arcieri_a_cavallo, "SpecialeCav": g_speciale_cav,
    "Ariete": g_ariete, "Mangano": g_mangano, "Balista": g_balista,
}
