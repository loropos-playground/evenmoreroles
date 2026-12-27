"""Boutons de pouvoir et icônes d'écran, sur fond transparent. python3 boutons.py && node rendu.js"""
import json
import os
import sys

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(ICI, "../illustrations"))
from dessin import *

IMAGES = {}


def image(chemin):
    """Le dessin tient dans un carré de 256 x 256, avec 12 de marge autour, quelle que soit la taille du PNG."""
    def garde(f):
        IMAGES[chemin] = f()
        return f
    return garde


def trait(d, couleur, w, bord=12):
    """Trait de couleur avec un contour noir."""
    return p(d, w=w + 2 * bord) + p(d, stroke=couleur, w=w)


GOUTTE = "M0 -40C-30 0 -34 38 0 40C34 38 30 0 0 -40Z"


# ================================================================ boutons de pouvoir, au nom du rôle
# Le jeu écrit le nom du pouvoir sur le bas du bouton : rien d'important sous y = 200.


@image("buttons/sheriff")
def _():
    eclair = p("M196 78L212 52L218 76L246 62L234 88L254 98L232 108L242 134L216 120L204 140L196 114Z", "#ffce3d", w=9) + p("M208 84L222 78L220 92L234 98L218 102L212 112Z", "#fff")
    canon = p("M56 74H190V118H112C108 132 100 140 84 140L70 206H18L40 128C30 118 32 78 56 74Z", "#8b98a2", w=13) + p("M64 86H180", stroke="#dfe8ee", w=8)
    crosse = p("M42 134L82 140L68 208C66 216 18 216 20 204Z", "#8a5a2c", w=12) + p("M50 150L36 198", stroke="#c98a4a", w=7)
    barillet = boite(76, 80, 48, 46, "#56636f", 10, 8) + p("M82 96H118M82 110H118", w=6)
    gachette = p("M92 142C92 172 122 170 124 126", w=11)
    chien = p("M50 76L38 52L62 58L70 74Z", "#56636f", w=9)
    return gachette + chien + canon + crosse + barillet + eclair + groupe(172, 172, 1.15, p(ETOILE, "#ffce3d", w=11))


@image("buttons/witch")
def _():
    eclats = "".join(groupe(x, y, s, p("M0 -24L6 -6L24 0L6 6L0 24L-6 6L-24 0L-6 -6Z", "#e6b8ff", w=8)) for x, y, s in ((30, 44, .9), (224, 30, .8), (230, 172, 1)))
    marque = "M-46 -46L46 46M46 -46L-46 46"
    return perso(128, 246, .68, "jaune", ombre=False) + groupe(124, 156, .92, p(marque, w=50) + p(marque, stroke="#a63bff", w=28) + p("M-44 -48L-6 -10", stroke="#e6b8ff", w=8)) + eclats


@image("buttons/vampire")
def _():
    bouche = p("M14 92C46 44 96 34 128 58C160 34 210 44 242 92C228 172 180 212 128 212C76 212 28 172 14 92Z", "#c51127", w=14)
    dedans = p("M40 96C80 78 176 78 216 96C204 152 168 180 128 180C88 180 52 152 40 96Z", "#3a0610", w=10)
    langue = p("M84 164C92 134 164 134 172 164C150 184 106 184 84 164Z", "#e0506a", w=8)
    dents = p("M50 94C90 80 166 80 206 94L196 106H172L160 156L146 104H110L96 156L84 106H60Z", "#fff", w=9)
    reflet = p("M40 80C60 62 84 58 104 66", stroke="#ff8a96", w=9)
    return bouche + dedans + langue + dents + reflet + groupe(160, 186, .62, p(GOUTTE, "#ff2b3d", w=14))


@image("buttons/penguin")
def _():
    ventre = p("M120 178C150 160 226 160 262 180C278 230 270 280 240 300H138C104 276 104 214 120 178Z", "#f4f7fa", w=11)
    face = p("M150 92C180 60 262 60 284 96C296 130 270 164 214 164C160 164 136 130 150 92Z", "#f4f7fa", w=11) + rond(200, 106, 15, NOIR) + rond(254, 104, 15, NOIR) + rond(205, 101, 5, "#fff") + rond(259, 99, 5, "#fff")
    bec = p("M258 116L346 140L258 164Z", "#ff9a1f", w=13)
    pieds = p("M84 340H160C174 340 174 370 158 370H76C60 370 66 340 84 340ZM206 340H282C298 340 298 370 280 370H200C186 370 190 340 206 340Z", "#ff9a1f", w=12)
    victime = perso(178, 214, .42, "orange", p("M306 90C292 116 292 132 304 134C318 132 318 116 306 90Z", "#7fd4ff", w=11), ombre=False, angle=14, flip=True)
    aile = trait("M74 158C104 178 136 180 166 168", "#444d55", 26, 11) + p("M84 158C108 172 134 174 158 164", stroke="#7d8994", w=6)
    return victime + perso(84, 222, .56, "noir", ventre + pieds, visiere=face + bec, sac=False, ombre=False) + aile


@image("buttons/thief")
def _():
    masque = VISIERE + p("M140 84C180 70 262 70 306 88V124C290 150 256 144 236 128C216 144 168 150 142 126Z", "#12161a", w=8) + ovale(194, 109, 21, 14, "#fff") + ovale(268, 109, 19, 14, "#fff") + rond(202, 110, 8, NOIR) + rond(276, 110, 8, NOIR)
    bonnet = p("M78 82C76 10 130 -14 184 -14C244 -12 282 26 280 74C220 50 140 52 78 82Z", "#3b434b", w=13) + p("M72 86C140 54 220 52 286 76L284 98C220 76 140 76 74 108Z", "#56636f", w=10)
    rayures = "".join(p(f"M80 {y}C140 {y + 14} 220 {y + 14} 270 {y}", stroke="#12161a", w=20) for y in (190, 234, 278))
    main = p("M118 176C116 154 148 150 160 162L176 180C182 200 160 214 140 208C126 204 118 192 118 176Z", "#56636f", w=11)
    return (perso(94, 244, .64, "blanc", rayures + p(CORPS, w=13) + bonnet, visiere=masque, sac=False, ombre=False)
            + carte(192, 134, 1.02, "#7a3bd0", texte(0, 28, "?", 82, contour=8), 12) + main)


@image("buttons/deathtask")
def _():
    casque = p("M58 82C58 26 94 8 128 8C162 8 198 26 198 82Z", "#ffce3d", w=13) + p("M44 78H212C228 78 228 102 212 102H44C28 102 28 78 44 78Z", "#f0a020", w=12) + p("M112 12C108 32 108 54 110 74M146 12C150 32 150 54 148 74", w=9) + p("M76 64C80 44 86 36 94 30", stroke="#fff3b8", w=8)
    feuille = boite(56, 72, 144, 164, "#9a6a35", 13, 12) + boite(72, 88, 112, 134, "#f7f4ea", 7, 5)
    lignes = "".join(boite(84, y, 22, 22, "#fff", 6, 4) + p(f"M118 {y + 11}H170", stroke="#8b98a2", w=9) for y in (118, 150, 182))
    return feuille + lignes + casque + chrono(200, 158, 42, .7)


@image("buttons/camouflager")
def _():
    fumee = "".join(rond(x, y, r + 10, NOIR) for x, y, r in ((44, 204, 26), (92, 216, 28), (150, 218, 30), (206, 206, 28))) + "".join(rond(x, y, r, "#dfe6ea") for x, y, r in ((44, 204, 26), (92, 216, 28), (150, 218, 30), (206, 206, 28)))
    return (perso(68, 208, .4, "gris", ombre=False) + perso(188, 208, .4, "gris", ombre=False, flip=True) + perso(128, 226, .56, "gris", ombre=False)
            + fumee + texte(128, 66, "?", 92, contour=20) + texte(44, 54, "?", 54, contour=16) + texte(212, 54, "?", 54, contour=16))


# ================================================================ boutons de réunion, à côté d'un joueur


@image("buttons/guess")
def _():
    d = "M128 10V58M128 198V246M10 128H58M198 128H246"
    return rond(128, 128, 82, "#2a0d12", 46) + p(d, w=44) + rond(128, 128, 82, "none", 20, "#ff4b42") + p(d, stroke="#ff4b42", w=20) + texte(128, 172, "?", 126, contour=6)


@image("buttons/recruit")
def _():
    plus = "M0 -34V34M-34 0H34"
    return perso(110, 246, .66, "rouge", ombre=False, visiere=VISIERE + p("M180 98L228 116M290 98L250 116", stroke="#c51111", w=14)) + groupe(196, 182, 1, p(plus, w=52) + p(plus, stroke="#fff", w=26))


# ================================================================ icônes de l'écran


@image("icons/arrow")
def _():
    return p("M128 14L222 118H168V236H88V118H34Z", "#ff4b42", w=20) + p("M128 44L74 104", stroke="#ffb0a8", w=12)


@image("icons/target")
def _():
    return viseur(128, 128, 78, w=20)


@image("icons/contract")
def _():
    return viseur(128, 128, 78, "#b45cff", w=20)


@image("icons/timer")
def _():
    return chrono(128, 146, 92, .7)


@image("icons/bite")
def _():
    return p("M22 58C80 86 176 86 234 58C230 118 196 142 128 142C60 142 26 118 22 58Z", "#c51127", w=16) + p("M62 104H112L88 206ZM144 104H194L168 206Z", "#fff", w=15) + groupe(168, 224, .4, p(GOUTTE, "#ff2b3d", w=24))


@image("icons/mark")
def _():
    d = "M56 56L200 200M200 56L56 200"
    return p(d, w=78) + p(d, stroke="#a63bff", w=44) + p("M56 52L108 104", stroke="#e6b8ff", w=11)


@image("icons/camouflage")
def _():
    return perso(116, 244, .66, "gris", ombre=False) + texte(196, 120, "?", 130, contour=24)


@image("icons/oil")
def _():
    flamme = p("M128 14C152 60 214 96 206 166C200 218 166 242 128 242C90 242 56 218 50 166C44 128 66 108 80 82C88 98 94 104 102 106C98 66 108 38 128 14Z", "#f0641a", w=18)
    return flamme + groupe(128, 176, 1.15, p(GOUTTE, "#23262e", w=12)) + p("M112 178C110 194 114 204 122 208", stroke="#8b98a2", w=8)


@image("icons/sabotage")
def _():
    return p("M128 20L244 226H12Z", "#ff4b42", w=22) + p("M128 92V150", stroke="#fff", w=26) + rond(128, 190, 15, "#fff")


@image("icons/vote")
def _():
    return groupe(128, 74, 1.1, boite(-46, -58, 92, 116, "#fff", 13, 6) + coche(0, -6, 1.3), 6) + p("M22 122H234L220 238H36Z", "#4a7bff", w=16) + boite(12, 104, 232, 36, "#7aa4ff", 14, 8) + groupe(128, 190, 1, p("M0 -26V26M-26 0H26", w=38) + p("M0 -26V26M-26 0H26", stroke="#fff", w=18))


@image("icons/tasks")
def _():
    return liste(128, 134, 1.18, 2, 3)


@image("icons/eject")
def _():
    grelot = lambda x, y: rond(x, y, 20, "#ffce3d", 12)
    return (p("M66 176C62 116 38 92 16 124C20 58 74 40 108 92Z", "#c51111", w=15) + p("M190 176C194 116 218 92 240 124C236 58 182 40 148 92Z", "#38b04a", w=15) + p("M74 178C80 110 100 70 128 32C156 70 176 110 182 178Z", "#7a3bd0", w=15)
            + boite(48, 172, 160, 44, "#ffce3d", 15, 14) + grelot(22, 132) + grelot(234, 132) + grelot(128, 34))


@image("icons/scales")
def _():
    plateau = lambda x: p(f"M{x} 66L{x - 42} 146M{x} 66L{x + 42} 146", w=10) + p(f"M{x - 50} 146H{x + 50}C{x + 42} 190 {x - 42} 190 {x - 50} 146Z", "#ffce3d", w=14)
    return trait("M128 60V212", "#ffce3d", 18) + trait("M62 66H194", "#ffce3d", 18) + p("M72 214H184V238H72Z", "#ffce3d", w=14) + plateau(62) + plateau(194) + rond(128, 48, 24, "#ffe27a", 14)


@image("icons/bell")
def _():
    return rond(128, 210, 24, "#e0862a", 14) + p("M128 30C70 30 58 84 56 134L30 186H226L200 134C198 84 186 30 128 30Z", "#ffce3d", w=18) + rond(128, 28, 16, "#e0862a", 12) + p("M84 132C86 92 94 72 112 62", stroke="#fff3b8", w=12)


if __name__ == "__main__":
    choix = sys.argv[1:] or list(IMAGES)
    os.makedirs(os.path.join(ICI, "build"), exist_ok=True)
    json.dump({k: f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="-12 -12 280 280" width="100%" height="100%" style="display:block">{IMAGES[k]}</svg>' for k in choix},
              open(os.path.join(ICI, "build/pages.json"), "w", encoding="utf-8"), ensure_ascii=False)
    print(len(choix), "images")
