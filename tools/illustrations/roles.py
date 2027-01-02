"""Une illustration par rôle de la V1. python3 roles.py && node rendu.js"""
import json
import os
import sys

from dessin import *

R = {}


def role(ident):
    def garde(f):
        R[ident] = f
        return f
    return garde


# ================================================================ Imposteurs

@role("impostor")
def _():
    couteau = groupe(366, 96, 1.35, COUTEAU, 12)
    corps = perso(388, 500, 1.02, "rouge", couteau + bras(COULEURS["rouge"], 366, 146, (266, 190)), ombre=False,
                  visiere=VISIERE + p("M180 98L228 116M290 98L250 116", stroke="#c51111", w=12))
    trou = ovale(392, 432, 206, 44, "#56636f", 10) + ovale(392, 432, 180, 34, "#07090b", 8)
    devant = p("M186 432C186 492 598 492 598 432H572C572 478 212 478 212 432Z", "#6b7883", w=8)
    grille = p("M618 446H748L772 484H632Z", "#6b7883", w=9) + p("M644 457H744M650 471H752", w=8)
    decoupe = '<defs><clipPath id="sortie"><path d="M0 0H784V432H572C572 478 212 478 212 432H0Z"/></clipPath></defs>'
    return (salle("#43202a", "#1c0d12", "#ff4b42", 400) + faisceau(392, -10, 200, 590, 432, "#ff8a7a", .22) + cadavre(112, 420, .62, "cyan")
            + trou + grille + decoupe + '<g clip-path="url(#sortie)">' + corps + "</g>" + devant)


@role("consigliere")
def _():
    loupe = p("M322 218L372 262", w=40) + p("M322 218L372 262", stroke="#7a4a22", w=24) + rond(396, 150, 74, "#bfe9ff", 14, extra='fill-opacity=".35"') + rond(396, 150, 74, "none", 24) + rond(396, 150, 74, "none", 12, "#e0b040") + p("M356 128C366 108 384 100 402 100", stroke="#fff", w=10)
    chapeau = p("M62 78C40 20 110 -26 190 -20C262 -16 300 22 288 62C230 40 130 44 62 78Z", "#7a1524", w=13) + p("M80 58C140 26 230 24 288 48", stroke="#e0b040", w=12) + p("M110 6C60 -40 50 -100 96 -120C100 -80 130 -60 142 -14Z", "#ff8a80", w=11) + p("M98 -100C100 -66 116 -40 128 -10", w=5)
    return (salle("#4a2230", "#241018", "#ff6a5e", 300) + faisceau(590, -10, 480, 700, 400, "#ffe9b0", .3)
            + perso(585, 418, .72, "bleu") + bulle(590, 86, 190, 140, groupe(590, 88, 1.35, p(ETOILE, "#ffce3d", w=6)), (590, 170))
            + perso(200, 446, .98, "violet", chapeau + loupe + bras(COULEURS["violet"], 318, 240)))


@role("loner")
def _():
    echarpe = p("M74 176C130 206 220 206 280 176L282 214C220 240 130 240 72 214Z", "#c51111", w=12) + p("M96 214C70 250 40 262 -10 250C6 280 60 300 124 232Z", "#c51111", w=12)
    sol = p("M-10 420C150 360 330 350 420 372C560 400 700 392 800 372V510H-10Z", "#0d1024", w=8)
    recrue = groupe(640, 398, .5, f'<g transform="translate(-175 -358)">{p(SAC, "none", "#9fb0ff", 9, "stroke-dasharray=&quot;18 16&quot;".replace("&quot;", chr(34)))}{p(CORPS, "#9fb0ff", "#9fb0ff", 9, "fill-opacity=" + chr(34) + ".12" + chr(34) + " stroke-dasharray=" + chr(34) + "18 16" + chr(34))}</g>')
    return (fond("#0b0f2a", "#46264f") + etoiles(70) + rond(330, 190, 126, "#f3e9c8") + rond(290, 150, 20, "#dccfa4") + rond(376, 220, 30, "#dccfa4") + rond(320, 260, 14, "#dccfa4") + sol
            + p("M190 440L330 372L380 376L300 462Z", "#000", extra='fill-opacity=".45"')
            + perso(330, 392, .86, "noir", echarpe) + recrue
            + groupe(640, 300, 1, p("M0 -22V22M-22 0H22", w=22) + p("M0 -22V22M-22 0H22", stroke="#ff5a50", w=11)))


@role("bounty-hunter")
def _():
    chapeau = p("M-20 74C60 40 290 36 370 70C330 104 60 106 -20 74Z", "#5b3420", w=13) + p("M76 64C84 -20 120 -36 180 -30C240 -36 276 -16 280 62Z", "#7a4a2a", w=13) + p("M80 50C140 32 220 32 280 48", stroke="#ff5a50", w=16)
    bandana = p("M78 168C140 192 220 192 280 168L276 214C240 250 216 270 180 284C150 266 100 240 76 214Z", "#c51111", w=12) + rond(130, 208, 7, "#fff") + rond(180, 226, 7, "#fff") + rond(230, 208, 7, "#fff")
    affiche = boite(-104, -140, 208, 290, "#e9d3a0", 9, 4) + boite(-80, -84, 160, 150, "#c9a868", 6) + groupe(0, 62, .38, f'<g transform="translate(-175 -358)">{p(SAC, COULEURS["citron"][1], w=13) + p(CORPS, COULEURS["citron"][0], w=13) + VISIERE}</g>') + texte(0, -94, "PRIME", 44, "#5b3420") + p("M-60 92H60M-40 116H40", stroke="#8a6a3a", w=9)
    clou = rond(0, -146, 8, "#8b98a2", 5)
    return (salle("#5a3424", "#2a1710", "#ffb070", 520) + groupe(540, 226, 1.12, affiche + clou, 4) + viseur(536, 240, 60)
            + chrono(706, 92, 48, .3) + perso(200, 452, .96, "marron", bandana + chapeau))


@role("evil-guesser")
def _():
    cornes = p("M92 66C60 30 56 -20 84 -50C92 -10 116 10 146 26Z", "#ff4b42", w=12) + p("M262 60C292 30 302 -10 284 -44C268 -10 240 6 216 24Z", "#ff4b42", w=12)
    yeux = VISIERE + p("M186 96L226 112L222 126L190 122ZM282 98L250 112L252 126L278 122Z", "#c51111")
    cartes = carte(352, 100, .86, "#1f45e0", p(ETOILE, "#ffce3d", w=6), -10) + carte(440, 88, .98, "#7a3bd0", texte(0, 26, "?", 78)) + carte(528, 100, .86, "#c51111", groupe(0, 4, .8, CRANE), 10)
    return (salle("#3a1530", "#1a0a18", "#e0389a", 200) + cartes + perso(610, 420, .84, "jaune", p("M296 70C310 92 312 106 300 108C288 106 288 92 296 70Z", "#7fd4ff", w=6), flip=True)
            + viseur(600, 300, 62) + perso(185, 452, 1, "noir", cornes + bras(COULEURS["noir"], 330, 200), visiere=yeux))


@role("inhibitor")
def _():
    gyro = lambda x: boite(x - 44, 34, 88, 18, "#56636f", 8, 4) + p(f"M{x - 32} 52V76C{x - 32} 108 {x + 32} 108 {x + 32} 76V52Z", "#ff3b30", w=8) + p(f"M{x - 14} 62V78", stroke="#ffd0c8", w=9)
    rayons = p("M170 74L-40 190V20ZM170 74L420 230L440 120ZM614 74L824 190V20ZM614 74L364 230L344 120Z", "#ff5a40", extra='fill-opacity=".28"')
    lame = groupe(356, 176, 1.25, COUTEAU, 14)
    return (salle("#5c1512", "#2a0908", "#ff4030") + rayons + gyro(170) + gyro(614)
            + p("M560 150H740V300H560Z", "#1a0a0a", w=9) + p("M578 226H620L636 184L660 268L678 226H722", stroke="#ff4b42", w=9)
            + perso(330, 456, 1.02, "rouge", lame + bras(COULEURS["rouge"], 356, 218),
                    visiere=VISIERE + p("M180 100L228 116M288 100L250 116", stroke="#ff3b30", w=12)))


@role("mercenary")
def _():
    bandeau = p("M76 74C130 50 230 48 276 74L278 100C220 76 130 78 72 104Z", "#c51111", w=11) + p("M80 88C40 80 10 100 -26 84C-10 116 20 124 78 104Z", "#c51111", w=11) + p("M80 92C50 110 30 140 0 142C30 160 70 140 88 108Z", "#a00d0d", w=11)
    cartouches = p("M84 176L270 276", stroke=NOIR, w=44) + p("M84 176L270 276", stroke="#6b4a26", w=28) + "".join(p(f"M{104 + 36 * i} {174 + 19.4 * i}L{92 + 36 * i} {200 + 19.4 * i}", stroke="#ffce3d", w=13) for i in range(5))
    vitesse = "".join(p(f"M{a} {b}H{a + c}", stroke="#fff", w=7, extra='stroke-opacity=".45"') for a, b, c in ((10, 200, 80), (0, 260, 60), (20, 330, 90), (0, 390, 50)))
    victimes = "".join(groupe(560 + 62 * i, 440, .55, CRANE) for i in range(3))
    return (salle("#54301a", "#26150c", "#ffa04a", 560) + chrono(560, 210, 150, .8, "#ff4b42") + vitesse + victimes
            + perso(250, 448, .98, "vert", bandeau + cartouches + groupe(372, 196, 1.2, COUTEAU, 40) + bras(COULEURS["vert"], 360, 230), angle=8))


@role("witch")
def _():
    chapeau = p("M-20 62C60 30 290 26 380 58C400 66 396 84 372 86C270 96 90 98 -12 90C-36 88 -40 70 -20 62Z", "#3b2160", w=13) + p("M75 60C100 -20 120 -90 215 -150C205 -120 225 -100 250 -96C225 -82 215 -70 220 -40L272 58Z", "#4b2a7a", w=13) + p("M84 34C150 14 210 14 262 32L270 58C200 44 140 44 76 60Z", "#58e83f", w=9) + boite(158, 14, 34, 36, "#ffce3d", 8, 4)
    chaudron = ovale(560, 446, 120, 16, "#000", extra='fill-opacity=".4"') + p("M452 330C430 400 470 446 560 446C650 446 690 400 668 330Z", "#2c3238", w=11) + ovale(560, 330, 116, 26, "#3b434b", 11) + ovale(560, 330, 94, 17, "#58e83f") + rond(520, 322, 15, "#9dff7a", 6) + rond(590, 316, 20, "#9dff7a", 6) + rond(556, 280, 12, "#9dff7a", 5) + rond(612, 262, 8, "#9dff7a", 5) + p("M480 360C480 390 494 410 510 418", stroke="#fff", w=8, extra='stroke-opacity=".25"')
    cibles = perso(470, 250, .36, "jaune", ombre=False) + perso(646, 250, .36, "cyan", ombre=False) + croix(470, 92, .9) + croix(646, 92, .9)
    baguette = p("M330 236L420 150", w=22) + p("M330 236L420 150", stroke="#8a5a2c", w=10) + rond(424, 146, 26, "#c05bff", extra='fill-opacity=".45"') + rond(424, 146, 11, "#f0d4ff")
    return (salle("#33204f", "#170e26", "#8cff6a", 560) + boite(420, 252, 280, 14, "#6b4a26", 7) + cibles + lueur(560, 310, 200, "#58e83f", .5) + chaudron
            + perso(200, 456, .85, "violet", chapeau + baguette + bras(COULEURS["violet"], 324, 240)))


@role("camouflager")
def _():
    gris = "gris"
    q = lambda x, y, t: texte(x, y, "?", t, "#fff", contour=14)
    fumee = "".join(rond(x, y, r, "#cfd8de", extra='fill-opacity=".6"') for x, y, r in ((60, 430, 70), (170, 460, 60), (300, 470, 70), (440, 462, 64), (560, 470, 76), (700, 440, 74), (740, 370, 40), (40, 350, 40)))
    return (salle("#4b565e", "#262d32", "#dfe8ee") + perso(120, 400, .7, gris) + perso(664, 400, .7, gris, flip=True) + perso(258, 424, .82, gris) + perso(530, 424, .82, gris, flip=True)
            + perso(394, 456, .98, gris) + q(110, 130, 84) + q(664, 130, 84) + q(394, 92, 100) + q(252, 112, 70) + q(536, 112, 70) + '<filter id="flou"><feGaussianBlur stdDeviation="16"/></filter><g filter="url(#flou)">' + fumee + "</g>")


@role("deathtask")
def _():
    casque = p("M56 78C56 -10 112 -34 176 -34C246 -34 296 -6 296 74Z", "#ffce3d", w=13) + p("M36 78H330C344 78 344 98 330 98H40C26 98 26 78 36 78Z", "#f0b020", w=11) + p("M150 -32C148 0 148 40 150 74M202 -32C206 0 206 40 204 74", w=9)
    ordre = bras(COULEURS["noir"], 344, 196)
    sueur = p("M44 60C30 86 28 100 42 104C56 102 56 86 44 60ZM310 40C296 66 296 80 308 84C322 82 322 66 310 40Z", "#7fd4ff", w=7)
    panneau = boite(500, 60, 230, 190, "#8b98a2", 10, 10) + boite(520, 80, 190, 150, "#1b2a33", 7, 6) + "".join(p(f"M520 {100 + 36 * i}C590 {100 + 36 * i} 620 {100 + 36 * j} 660 {100 + 36 * j}", stroke=c, w=11) for i, j, c in ((0, 2, "#ff4b42"), (1, 0, "#ffce3d"), (2, 3, "#4a7bff"), (3, 1, "#ed54ba")))
    return (salle("#5a4a1c", "#2a220c", "#ffd86a", 560) + panneau + perso(596, 436, .74, "bleu", sueur) + chrono(424, 104, 62, .72)
            + perso(180, 456, .98, "noir", casque + ordre) + liste(362, 292, .82, 0, 4, 8))


@role("penguin")
def _():
    ventre = p("M120 178C150 160 226 160 262 180C278 230 270 280 240 300H138C104 276 104 214 120 178Z", "#f4f7fa", w=9)
    bec = p("M252 118L344 138L254 160Z", "#ff9a1f", w=11) + p("M256 139H316", w=6)
    pieds = p("M84 344H160C172 344 172 368 158 368H76C62 368 66 344 84 344ZM206 344H282C296 344 296 368 280 368H200C188 368 190 344 206 344Z", "#ff9a1f", w=10)
    aile = p("M78 170C20 190 -10 250 -4 300C40 296 80 270 96 226Z", "#23262e", w=12)
    face = p("M150 92C180 60 262 60 284 96C296 130 270 164 214 164C160 164 136 130 150 92Z", "#f4f7fa", w=9) + rond(196, 108, 12, NOIR) + rond(250, 106, 12, NOIR) + rond(200, 104, 4, "#fff") + rond(254, 102, 4, "#fff")
    corde = p("M306 344C390 350 420 306 486 316", w=20) + p("M306 344C390 350 420 306 486 316", stroke="#d9b070", w=9)
    lien = p("M66 214C130 238 220 238 284 214", w=34) + p("M66 214C130 238 220 238 284 214", stroke="#d9b070", w=18)
    neige = etoiles(60, 480, 4)
    return (fond("#5fb4e6", "#d4f0ff") + p("M0 330L120 200L210 300L340 160L480 320L600 210L784 340V400H0Z", "#fff", w=0, extra='fill-opacity=".65"') + p("M-10 386C200 366 560 366 794 386V510H-10Z", "#eaf7ff", w=8) + p("M60 440H180M420 470H560M620 430H700", stroke="#a9d8ee", w=8) + neige
            + perso(280, 448, 1, "noir", ventre + pieds, aile, visiere=face + bec, sac=False, flip=True) + corde
            + perso(560, 430, .74, "orange", lien, angle=-14))


@role("vampire")
def _():
    cape = p("M84 180C40 150 6 90 -14 20C-40 90 -44 160 -30 214C-60 260 -80 310 -90 372C-60 350 -34 352 -14 372C14 352 40 352 66 372L96 330ZM268 180C314 150 340 90 360 20C388 90 392 160 376 214C406 260 428 310 438 372C408 350 380 352 360 372C334 352 306 352 282 372L256 330Z", "#8e1420", w=13)
    crocs = p("M196 146H220L208 184ZM238 146H262L250 184Z", "#fff", w=8)
    cheveux = p("M76 118C70 40 120 6 182 6C250 6 288 44 284 92C262 60 240 54 216 82C196 52 150 50 136 90C116 84 90 92 76 118Z", "#15181d", w=11)
    morsure = rond(118, 196, 8, "#ff2b2b", 5) + rond(146, 200, 8, "#ff2b2b", 5) + p("M118 206V232M146 210V228", stroke="#ff2b2b", w=6)
    fenetre = p("M330 280V130C330 80 370 50 400 30C430 50 470 80 470 130V280Z", "#1a2148", w=16) + rond(404, 130, 42, "#f3e9c8") + p("M400 34V280M332 160H468M332 226H468", w=8)
    briques = "".join(boite(x * 112 - (56 if y % 2 else 0), y * 56, 106, 50, ("#352b40", "#2e2638", "#3a3046")[(x * 3 + y) % 3], 0, 4) for y in range(7) for x in range(9))
    return (fond("#1c1626", "#1c1626") + briques + lueur(210, 250, 330, "#c51111", .75) + fenetre + plancher("#1a1420")
            + perso(610, 436, .8, "blanc", morsure) + chrono(706, 96, 44, .16) + perso(226, 456, .94, "noir", crocs + cheveux, cape))


# ================================================================ Coéquipiers

@role("crewmate")
def _():
    fils = [("#ff4b42", 0, 1), ("#4a7bff", 1, 3), ("#ffce3d", 2, 0)]
    panneau = boite(400, 50, 330, 290, "#8b98a2", 11, 14) + boite(428, 78, 274, 234, "#17242c", 8, 8)
    for c, i, j in fils:
        y1, y2 = 108 + 58 * i, 108 + 58 * j
        panneau += p(f"M428 {y1}C540 {y1} 590 {y2} 702 {y2}", w=24) + p(f"M428 {y1}C540 {y1} 590 {y2} 702 {y2}", stroke=c, w=13)
    panneau += p("M428 282C480 282 500 290 530 282", w=24) + p("M428 282C480 282 500 290 530 282", stroke="#ed54ba", w=13) + p("M702 224H640", w=24) + p("M702 224H640", stroke="#ed54ba", w=13)
    panneau += p("M530 282L548 270M530 282L552 284M530 282L546 296", stroke="#ffe9a0", w=5)
    cle = groupe(352, 178, 1, p("M-8 60V-20C-34 -34 -34 -66 -14 -80V-50H14V-80C34 -66 34 -34 8 -20V60C8 72 -8 72 -8 60Z", "#c9d3da", w=9), 24)
    return salle("#2c5a72", "#152c38", "#7dc4ff", 520) + panneau + perso(210, 452, 1, "bleu", cle + bras(COULEURS["bleu"], 340, 224))


@role("tracker")
def _():
    antenne = p("M120 34L96 -40", w=20) + p("M120 34L96 -40", stroke="#8b98a2", w=8) + rond(94, -46, 15, "#49d46a", 8) + p("M60 -66C48 -52 48 -38 58 -24M130 -70C142 -58 142 -42 132 -28", stroke="#49d46a", w=8)
    ecran = boite(336, 40, 408, 310, "#56636f", 11, 16) + boite(358, 62, 364, 266, "#0b2a26", 8, 8)
    salles = "".join(boite(a, b, c, d, "#12443c", 5, 6, "#3fae92") for a, b, c, d in ((384, 84, 92, 66), (516, 78, 110, 70), (656, 96, 48, 70), (384, 200, 80, 96), (502, 196, 88, 60), (626, 210, 76, 90)))
    liens = p("M476 116H516M626 116H656M430 150V200M546 148V196M664 166V210M464 236H502M590 236H626", stroke="#3fae92", w=9)
    piste = p("M424 262L424 120L570 114L546 226L660 250", stroke="#ffce3d", w=6, extra='stroke-dasharray="4 14"')
    cible = lueur(662, 252, 70, "#ff4b42", .8) + rond(662, 252, 26, "none", 5, "#ff4b42") + rond(662, 252, 11, "#ff4b42", 5)
    empreintes = "".join(groupe(330 + 74 * i, 430 + (i % 2) * 24, .8, ovale(0, 0, 18, 9, "#ff4b42") + rond(24, 0, 6, "#ff4b42"), -8, extra='opacity=".75"') for i in range(6))
    return salle("#1f4c44", "#10282a", "#5fe0b0", 540) + ecran + liens + salles + piste + cible + empreintes + perso(180, 454, .98, "vert", antenne)


@role("judge")
def _():
    boucles = "".join(rond(x, y, 24, "#f3f3f6", 9) for x, y in ((74, 86), (62, 126), (62, 168), (72, 208), (286, 60), (112, 40), (152, 18), (196, 10), (240, 20)))
    perruque = p("M70 118C64 40 120 0 186 2C250 2 292 40 288 78C240 58 150 56 122 88C112 120 108 170 96 214L56 206Z", "#f3f3f6", w=11) + boucles
    marteau = groupe(424, 128, 1.15, p("M0 20V130", w=28) + p("M0 20V130", stroke="#8a5a2c", w=14) + boite(-62, -36, 124, 60, "#a0672f", 11, 8) + boite(-46, -38, 14, 64, "#ffce3d", 5) + boite(32, -38, 14, 64, "#ffce3d", 5), 32)
    pupitre = boite(20, 380, 390, 130, "#6b3f1d", 11, 6) + boite(4, 356, 422, 34, "#8a5a2c", 11, 6) + groupe(210, 446, 1.2, p("M0 -34V26M-34 -22H34M-34 -22L-50 10H-18ZM34 -22L18 10H50ZM-18 26H18", stroke="#ffce3d", w=6))
    return (salle("#4a3a5e", "#221a2e", "#c9b2ff", 600) + faisceau(618, -10, 510, 730, 412) + perso(618, 432, .82, "orange", p("M40 60C26 86 24 100 38 104C52 102 52 86 40 60Z", "#7fd4ff", w=7), flip=True)
            + perso(196, 440, .98, "noir", perruque + bras(COULEURS["noir"], 356, 196)) + marteau + pupitre)


@role("journalist")
def _():
    chapeau = p("M20 70C80 48 280 44 344 66C330 92 60 100 20 70Z", "#8a6a3a", w=12) + p("M78 60C84 -10 110 -24 180 -24C250 -24 270 -10 276 54Z", "#a8854c", w=12) + p("M80 44C140 28 220 28 276 40", stroke=NOIR, w=18) + groupe(110, 6, 1, boite(-30, -34, 60, 46, "#fff", 8, 3) + p("M-18 -20H18M-18 -6H10", stroke="#8b98a2", w=6), -12)
    appareil = groupe(352, 208, 1, boite(-52, -36, 108, 76, "#2c3238", 10, 9) + boite(-26, -56, 44, 24, "#56636f", 8, 4) + rond(4, 2, 28, "#8b98a2", 8) + rond(4, 2, 16, "#a9d8e6", 6) + rond(42, -22, 7, "#ff4b42", 4))
    eclair = lueur(430, 230, 210, "#fff", .8)
    carnet = groupe(664, 118, 1, boite(-70, -84, 140, 172, "#f7f4ea", 9, 8) + p("M-46 -96V-72M-16 -96V-72M14 -96V-72M44 -96V-72", w=9) + perso(-26, 10, .17, "rose", ombre=False) + perso(28, 10, .17, "cyan", ombre=False) + p("M-44 36H44M-44 58H20", stroke="#8b98a2", w=7), 7)
    console = boite(500, 262, 128, 160, "#56636f", 10, 8) + boite(516, 278, 96, 58, "#0b2a26", 7, 5) + p("M526 312L546 294L566 314L586 290L602 308", stroke="#49d46a", w=6) + rond(534, 366, 10, "#ff4b42", 5) + rond(564, 366, 10, "#ffce3d", 5) + rond(594, 366, 10, "#49d46a", 5)
    return (salle("#38506e", "#1a2736", "#a8ccff", 480) + console + perso(470, 432, .58, "rose") + perso(664, 432, .58, "cyan", flip=True) + eclair + carnet
            + perso(180, 456, .96, "blanc", chapeau + appareil + bras(COULEURS["blanc"], 316, 238)))


@role("doctor")
def _():
    miroir = p("M80 66C140 44 220 44 278 62", w=26) + p("M80 66C140 44 220 44 278 62", stroke="#fff", w=13) + rond(222, 36, 32, "#c9d3da", 10) + rond(222, 36, 11, "#5f8ea0", 5)
    stetho = p("M118 176C116 250 220 260 236 178M176 236V276", w=22) + p("M118 176C116 250 220 260 236 178M176 236V276", stroke="#2c3238", w=10) + rond(176, 284, 20, "#c9d3da", 9)
    trousse = ovale(330, 452, 70, 9, "#000", extra='fill-opacity=".4"') + p("M306 376V362C306 346 354 346 354 362V376", w=11) + boite(270, 376, 120, 74, "#fff", 10, 9) + p("M320 392H340V404H352V424H340V436H320V424H308V404H320Z", "#ff4b42", w=5)
    return (salle("#2a6470", "#143038", "#a0f0f0", 540) + chrono(590, 160, 104, .24, "#4ab8ff") + texte(442, 190, "≈", 110, "#fff", contour=14)
            + cadavre(590, 440, .78, "rouge") + perso(170, 452, .98, "blanc", stetho + miroir) + trousse)


@role("hacker")
def _():
    capuche = p("M64 190C44 60 90 -6 184 -6C270 -6 306 50 298 88C270 50 220 44 180 52C130 60 118 110 124 186Z", "#15301f", w=12)
    lunettes = VISIERE + p("M168 104H280M168 120H250M168 136H270", stroke="#49ff8a", w=6)
    plan = boite(322, 30, 432, 300, "#2c3238", 11, 12) + boite(342, 50, 392, 260, "#04140c", 8, 6)
    salles = (((362, 70, 104, 82), 2), ((492, 70, 104, 82), 0), ((622, 70, 92, 82), 1), ((362, 204, 104, 86), 3), ((492, 204, 104, 86), 1), ((622, 204, 92, 86), 0))
    plan += p("M466 110H492M596 110H622M414 152V204M544 152V204M668 152V204M466 246H492M596 246H622", stroke="#2ccf6a", w=8)
    for (a, b, c, d), n in salles:
        plan += boite(a, b, c, d, "#0a3a20" if n else "#07180f", 5, 5, "#2ccf6a") + texte(a + c / 2, b + d / 2 + 19, n, 56, "#7dffb0" if n else "#2a7a4c")
    portable = p("M330 440L352 362H502L524 440Z", "#3b434b", w=10) + p("M356 424L368 378H486L498 424Z", "#15191d", w=5) + p("M376 392H478M372 408H484", stroke="#49ff8a", w=6, extra='stroke-dasharray="10 7"')
    return fond("#07130d", "#0c2417") + lueur(540, 180, 380, "#2ccf6a", .4) + plancher("#08160f") + plan + perso(190, 454, .98, "noir", capuche + bras(COULEURS["noir"], 316, 300), visiere=lunettes) + portable


@role("snitch")
def _():
    porte_voix = groupe(326, 176, 1, p("M-14 -18L92 -64V72L-14 26Z", "#ffce3d", w=11) + boite(-40, -22, 30, 52, "#e0862a", 10, 6) + ovale(92, 4, 15, 68, "#fff3c0", 9) + p("M-4 28L8 66H32L22 34Z", "#56636f", w=9))
    ondes = "".join(p(f"M{448 + 34 * i} {250 - 24 * i}C{470 + 38 * i} {270} {470 + 38 * i} {310} {448 + 34 * i} {330 + 24 * i}", stroke="#ffce3d", w=9, extra=f'stroke-opacity="{1 - .25 * i}"') for i in range(2))
    mechant = lambda x, s, f=False: perso(x, 424, s, ("#ff4b42", "#8e1420"), flip=f, visiere=VISIERE + p("M182 100L228 116M288 100L250 116", stroke="#c51111", w=12))
    return (salle("#4a5a24", "#222a10", "#e8ff8a", 300) + mechant(580, .52) + mechant(706, .52, True) + fleche(580, 186, 90, 1.05) + fleche(706, 186, 90, 1.05)
            + ondes + liste(440, 100, .92, 5, 5, -6) + perso(180, 456, .98, "citron", porte_voix + bras(COULEURS["citron"], 322, 226)))


@role("double-agent")
def _():
    c, d = COULEURS["bleu"]
    clip = '<defs><clipPath id="gauche"><rect x="0" y="-60" width="175" height="460"/></clipPath><clipPath id="droite"><rect x="175" y="-60" width="260" height="460"/></clipPath></defs>'
    moitie = lambda col, cl: f'<g clip-path="url(#{cl})">' + p(SAC, COULEURS[col][1], w=13) + p(CORPS, COULEURS[col][1]) + p("M84 262V140C84 66 126 32 182 32C238 32 268 70 268 140V210C240 250 150 268 84 262Z", COULEURS[col][0]) + p(CORPS, w=13) + "</g>"
    lun = VISIERE + p("M150 92H296V116C296 140 270 146 250 142C236 138 232 122 228 112C222 124 218 142 196 144C168 146 150 136 150 114Z", "#12161a", w=8) + p("M164 100L186 100M240 100H262", stroke="#fff", w=6, extra='stroke-opacity=".7"')
    chapeau = p("M34 62C100 40 270 38 332 58C322 84 60 90 34 62Z", "#2c3238", w=12) + p("M86 54C92 -10 120 -22 180 -18C240 -22 266 -8 270 48Z", "#3b434b", w=12) + p("M88 38C140 24 220 24 270 34", stroke="#c51111", w=14)
    cravate = p("M176 176L192 190L184 204L200 262L178 284L156 262L170 204L160 190Z", "#12161a", w=8)
    agent = clip + ovale(392, 455, 118, 15, "#000", extra='fill-opacity=".4"') + groupe(392, 456, 1.06, '<g transform="translate(-175 -358)">' + moitie("bleu", "gauche") + moitie("rouge", "droite") + cravate + lun + chapeau + "</g>")
    return (boite(0, 0, 392, H, "#1d3f7a") + boite(392, 0, 392, H, "#7a1a1a") + lueur(392, 240, 330, "#fff", .35) + boite(0, 390, 392, 110, "#0f2142") + boite(392, 390, 392, 110, "#3a0b0b") + p(f"M0 390H{W}", stroke=NOIR, w=7)
            + perso(120, 424, .68, "cyan") + perso(664, 424, .68, "noir", groupe(330, 214, 1, COUTEAU, 20) + bras(COULEURS["noir"], 318, 250), flip=True) + p("M392 0V500", stroke="#fff", w=4, extra='stroke-opacity=".35"') + agent)


@role("nice-guesser")
def _():
    aureole = ovale(184, -14, 74, 19, "none", 24) + ovale(184, -14, 74, 19, "none", 11, "#ffe27a")
    ampoule = groupe(0, 0, 1, p("M-34 -10C-34 -58 34 -58 34 -10C34 10 18 20 16 38H-16C-18 20 -34 10 -34 -10Z", "#ffe27a", w=8) + boite(-15, 38, 30, 20, "#8b98a2", 7, 4) + p("M-12 -4L-4 10L4 -4L12 10", w=5))
    rayons = "".join(p(f"M{404 + math.cos(a) * 62:.0f} {112 + math.sin(a) * 62:.0f}L{404 + math.cos(a) * 82:.0f} {112 + math.sin(a) * 82:.0f}", stroke="#ffe27a", w=9) for a in (math.pi * t for t in (-.95, -.72, -.5, -.28, -.05)))
    return (salle("#23607c", "#112e3c", "#a8e8ff", 200) + rayons + groupe(404, 124, 1.15, ampoule)
            + perso(610, 432, .82, "rouge", flip=True, visiere=VISIERE + p("M182 100L228 116M288 100L250 116", stroke="#c51111", w=12)) + viseur(602, 312, 62, "#49d46a")
            + carte(706, 96, .82, "#c51111", groupe(0, 4, .8, CRANE), 8) + coche(738, 150, 1) + perso(186, 454, .98, "cyan", aureole + bras(COULEURS["cyan"], 330, 208)))


@role("sheriff")
def _():
    chapeau = p("M-40 70C0 30 70 62 90 48C96 -20 110 -50 140 -52C160 -54 170 -40 182 -40C196 -40 206 -54 226 -50C254 -46 264 -16 272 46C296 60 360 28 402 66C360 104 280 92 180 92C80 92 0 106 -40 70Z", "#a0672f", w=13) + p("M90 46C140 62 220 62 272 44L274 62C220 80 140 80 86 64Z", "#4a2a14", w=7)
    etoile = groupe(150, 224, 1.25, p(ETOILE, "#ffce3d", w=8))
    arme = groupe(346, 206, 1, p("M-20 -16H92V-34H106V16H22L12 60H-24L-14 16H-20Z", "#8b98a2", w=11) + rond(34, 0, 9, "#56636f", 5) + p("M-8 26L-16 54", stroke="#6b3f1d", w=14))
    cactus = p("M640 400V230C640 200 684 200 684 230V400ZM640 330H610C590 330 584 316 584 300V276M684 300H712C730 300 736 288 736 272V250", "#2f7a3a", w=10) + p("M640 330H610C592 330 586 316 586 300V276M684 300H710C728 300 734 288 734 272V250", stroke="#2f7a3a", w=28) + p("M655 240V390M669 240V390", stroke="#1d5226", w=5)
    return (fond("#ff9a3d", "#ffd98a") + rond(480, 250, 120, "#fff0b0") + p("M0 330L70 330L90 250H190L210 330H500L516 280H600L620 330H784V400H0Z", "#c4602a") + p("M-10 380H794V510H-10Z", "#e0944a", w=7) + p("M60 430H150M420 460H560M650 440H730", stroke="#b86a2c", w=7) + cactus
            + rond(560, 188, 13, "#ffce3d", 6) + rond(524, 188, 13, "#ffce3d", 6) + perso(220, 456, .98, "bleu", etoile + chapeau + arme + bras(COULEURS["bleu"], 330, 228)))


@role("mayor")
def _():
    chapeau = p("M92 60V-96C92 -112 104 -118 180 -118C256 -118 268 -112 268 -96V60Z", "#23262e", w=13) + p("M92 18H268V46H92Z", "#c51111", w=9) + p("M20 60H342C358 60 358 88 342 88H20C4 88 4 60 20 60Z", "#2c3238", w=12) + p("M112 -96V10", stroke="#fff", w=8, extra='stroke-opacity=".2"')
    echarpe = p("M84 186L112 170L272 280L254 304Z", "#fff", w=11) + p("M96 194L260 306", stroke="#1f45e0", w=13) + p("M112 178L268 284", stroke="#ff4b42", w=13)
    urne = ovale(560, 452, 140, 14, "#000", extra='fill-opacity=".4"') + p("M440 300H680L664 450H456Z", "#4a7bff", w=11) + boite(424, 278, 272, 34, "#6b98ff", 11, 6) + boite(494, 288, 132, 12, NOIR, 0, 5) + texte(560, 412, "×2", 104, "#fff", contour=14)
    bulletin = lambda x, y, a: groupe(x, y, 1, boite(-44, -56, 88, 112, "#fff", 9, 5) + coche(0, 0, 1.1), a)
    fanions = p("M0 30Q392 110 784 30", w=6) + "".join(groupe(x, 30 + 40 * (1 - ((x - 392) / 392) ** 2), 1, p("M-24 0H24L0 46Z", c, w=6)) for x, c in zip(range(50, 780, 76), ["#ff4b42", "#fff", "#4a7bff"] * 4))
    return salle("#2f4d8a", "#16264a", "#a8c4ff", 560) + fanions + bulletin(520, 224, -14) + bulletin(606, 214, 12) + urne + perso(200, 458, .92, "jaune", echarpe + chapeau)


@role("voyante")
def _():
    turban = p("M66 92C40 20 110 -30 186 -28C262 -30 318 20 288 84C230 50 130 54 66 92Z", "#7a3bd0", w=13) + p("M70 74C120 20 210 6 290 40M100 14C160 10 240 40 288 80", w=7) + rond(200, 14, 20, "#38f0d8", 9) + p("M196 -8C180 -50 196 -86 226 -100C232 -66 226 -30 210 -6Z", "#ffce3d", w=9)
    boule = lueur(408, 330, 220, "#c58bff", .8) + p("M340 440L360 398H456L476 440Z", "#8a5a2c", w=10) + rond(408, 326, 88, "#8f6bff", 11) + rond(408, 326, 74, "#c9b2ff", extra='fill-opacity=".55"') + p("M352 306C360 278 380 262 404 260", stroke="#fff", w=11) + p("M370 350C390 330 410 370 446 340", stroke="#fff", w=7, extra='stroke-opacity=".6"')
    rideau = p("M0 0H130C120 140 70 240 0 300Z", "#8e1440", w=9) + p("M784 0H654C664 140 714 240 784 300Z", "#8e1440", w=9)
    nappe = p("M250 436H794V510H250Z", "#4b2a7a", w=9) + p("M250 462H794", stroke="#ffce3d", w=6)
    return (fond("#1d1140", "#40206e") + etoiles(60, 380, 8) + rideau + plancher("#1a0f33") + carte(330, 124, 1.15, "#c51111", groupe(0, 4, .9, CRANE), -9) + texte(408, 142, "/", 80) + carte(486, 124, 1.15, "#1f45e0", p(ETOILE, "#ffce3d", w=6), 9)
            + perso(172, 452, .94, "rose", turban + bras(COULEURS["rose"], 304, 260)) + perso(660, 424, .62, "vert", flip=True) + nappe + boule)


@role("tosseur")
def _():
    piece = ovale(392, 104, 66, 72, "#c98a1a", 11) + ovale(384, 104, 58, 66, "#ffce3d", 7) + texte(384, 132, "?", 84, "#8a5a10")
    elan = p("M340 250C346 220 352 206 360 190M392 256V200M444 250C438 220 432 206 424 190", stroke="#ffe9a0", w=8)
    haut = p("M96 46C130 20 250 14 288 52L290 82C220 60 130 62 74 92Z", "#2f7a3a", w=11) + p("M276 74C320 70 352 82 366 100C330 104 300 100 276 92Z", "#2f7a3a", w=10)
    return (salle("#285c4c", "#122c24", "#a0ffd0") + faisceau(140, -10, 40, 240, 410) + faisceau(644, -10, 544, 744, 410)
            + perso(140, 428, .72, "bleu") + perso(644, 428, .72, "orange", flip=True)
            + groupe(262, 200, 1, p("M-26 -12H26M-26 14H26", w=24) + p("M-26 -12H26M-26 14H26", stroke="#49d46a", w=12))
            + groupe(522, 200, 1, p("M-26 -12H26M-26 14H26M18 -36L-18 38", w=24) + p("M-26 -12H26M-26 14H26M18 -36L-18 38", stroke="#ff4b42", w=12))
            + elan + piece + perso(392, 474, .66, "vert", haut))


@role("sniffeur")
def _():
    nez = p("M262 130C290 104 352 110 360 146C366 182 316 200 280 184C258 174 250 146 262 130Z", "#e8a070", w=12) + ovale(338, 134, 22, 17, "#2c1a14", 8) + p("M286 172C296 180 310 182 322 178", w=7)
    oreilles = p("M96 60C40 40 0 90 10 170C16 210 60 204 72 160C80 120 100 100 118 80Z", "#6b3f1d", w=12)
    odeur = "".join(p(f"M{360 + 6 * i} {330 + 26 * i}C{420 + 6 * i} {290 + 26 * i} {470} {370 + 18 * i} {540} {322 + 24 * i}", stroke="#ff5a50", w=11, extra=f'stroke-opacity="{.85 - .2 * i}"') for i in range(3))
    casquette = p("M84 74C90 6 140 -14 190 -12C246 -10 276 24 278 66C220 48 140 50 84 74Z", "#8a6a3a", w=12) + p("M270 60C310 54 350 64 366 84C330 92 296 88 268 80Z", "#6b4a26", w=10) + p("M100 40L264 40M136 0L130 62M220 -8L226 56", w=4, extra='stroke-opacity=".5"')
    return (salle("#5c4228", "#2a1d10", "#ffd49a", 300) + boite(560, 60, 180, 332, "#2a1a12", 11, 6) + lueur(650, 260, 170, "#c51111", .6)
            + perso(652, 414, .74, ("#7a1520", "#430a14"), groupe(326, 196, 1.1, COUTEAU, 14) + bras(("#7a1520", "#430a14"), 322, 236), flip=True, visiere=VISIERE + p("M182 100L228 116M288 100L250 116", stroke="#ff3b30", w=12))
            + odeur + "".join(groupe(300 + 70 * i, 440 + (i % 2) * 24, .8, ovale(0, 0, 18, 9, "#c51111") + rond(24, 0, 6, "#c51111"), 0, extra='opacity=".8"') for i in range(5))
            + perso(170, 456, .96, "marron", oreilles + casquette + nez, angle=6))


# ================================================================ Neutres

@role("thief")
def _():
    masque = VISIERE + p("M140 88C180 74 262 74 304 90V122C290 146 256 140 236 126C216 140 170 146 144 124Z", "#12161a", w=8) + ovale(194, 110, 18, 11, "#fff") + ovale(266, 110, 16, 11, "#fff") + rond(200, 110, 6, NOIR) + rond(272, 110, 6, NOIR) + p("M144 100L70 84M144 114L66 126", stroke="#12161a", w=12)
    bonnet = p("M78 82C76 10 130 -14 184 -14C244 -12 282 26 280 74C220 50 140 52 78 82Z", "#23262e", w=12) + p("M72 86C140 54 220 52 286 76L284 98C220 76 140 76 74 108Z", "#3b434b", w=9)
    rayures = "".join(p(f"M{76} {y}C140 {y + 14} 220 {y + 14} {274} {y}", stroke="#12161a", w=17) for y in (188, 226, 264))
    sac = groupe(64, 170, 1, p("M-30 -30C-96 0 -116 90 -70 130C-30 156 50 146 62 100C74 50 40 0 4 -30Z", "#b08a4a", w=12) + p("M-40 -34H14L20 -60H-46Z", "#c9a868", w=10) + p("M-58 40C-40 20 0 20 20 44", w=6, extra='stroke-opacity=".5"'))
    toits = p("M0 330L80 270L160 330V420H0ZM600 320L700 240L800 320V420H600Z", "#151a3a", w=8) + boite(40, 350, 34, 34, "#ffce3d", 6) + boite(680, 330, 40, 40, "#ffce3d", 6)
    vol = carte(486, 196, 1.2, "#7a3bd0", groupe(0, 4, .9, CRANE), 14) + p("M560 190C600 180 626 200 640 230M560 226C590 224 606 238 616 256", stroke="#fff", w=7, extra='stroke-opacity=".5" stroke-dasharray="14 12"')
    return (fond("#0d1236", "#2f3a78") + etoiles(60, 300, 3) + p("M640 60A56 56 0 1 0 706 126A46 46 0 1 1 640 60Z", "#f3e9c8") + toits + p("M-10 396H794V510H-10Z", "#20264e", w=8) + p("M0 440H784M120 396V440M320 396V440M520 396V440M220 440V500M420 440V500M620 440V500", stroke="#000", w=4, extra='stroke-opacity=".35"')
            + perso(646, 432, .66, "cyan", p("M44 60C30 86 28 100 42 104C56 102 56 86 44 60Z", "#7fd4ff", w=7), flip=True) + vol
            + perso(260, 456, .98, "blanc", rayures + p(CORPS, w=13) + bonnet + bras(COULEURS["noir"], 372, 180), sac, visiere=masque, sac=False))


@role("jester")
def _():
    chapeau = (p("M80 100C30 20 -20 -10 -80 40C-60 -60 60 -80 130 10L150 70Z", "#c51111", w=13) + p("M275 100C320 20 370 -10 430 40C400 -60 290 -80 230 10L210 70Z", "#38b04a", w=13) + p("M112 84C130 -20 130 -100 250 -140C220 -100 230 -40 236 80Z", "#7a3bd0", w=13)
               + p("M70 100C130 70 220 68 284 92", w=30) + p("M70 100C130 70 220 68 284 92", stroke="#ffce3d", w=16) + rond(-80, 42, 24, "#ffce3d", 10) + rond(252, -142, 24, "#ffce3d", 10) + rond(430, 44, 24, "#ffce3d", 10))
    fan = "".join(p(f"M392 -160L{392 + math.tan(a) * 560:.0f} 400L{392 + math.tan(a + .12) * 560:.0f} 400Z", "#5b2a9a" if i % 2 else "#a8862e") for i, a in enumerate([-1.08 + .12 * j for j in range(18)]))
    sourire = p("M196 176C214 214 268 210 282 172C262 188 218 192 196 176Z", "#fff", w=8)
    votes = "".join(groupe(x, y, 1, boite(-30, -38, 60, 76, "#fff", 8, 5) + croix(0, 0, .62, "#ff4b42"), a) for x, y, a in ((90, 110, -16), (190, 60, 10), (600, 64, -8), (704, 130, 14), (640, 200, 6), (120, 226, 12)))
    return (fond("#2c1356", "#2c1356") + fan + lueur(392, 250, 280, "#ffd257", .45) + plancher("#4a2018") + ovale(392, 470, 330, 56, "#8f4a2a", 8) + ovale(392, 466, 300, 44, "none", 7, "#ffce3d")
            + votes + perso(392, 466, .84, "rose", sourire + chapeau, angle=-5))


@role("arsonist")
def _():
    def feu(x, y, s):
        return groupe(x, y, s, p("M0 0C-60 0 -76 -50 -50 -92C-44 -70 -34 -64 -26 -62C-40 -110 -8 -150 12 -178C10 -130 50 -110 40 -66C52 -74 56 -90 56 -100C86 -50 66 0 0 0Z", "#e8590c", w=9) + p("M2 -4C-32 -4 -40 -36 -22 -62C-14 -44 -6 -44 -2 -50C-6 -76 8 -92 16 -108C16 -76 36 -64 30 -36C28 -14 18 -4 2 -4Z", "#ffc23d"))
    torche = groupe(376, 150, 1, p("M0 90V-4", w=30) + p("M0 90V-4", stroke="#8a5a2c", w=16) + boite(-20, -22, 40, 26, "#56636f", 8, 4), 16) + groupe(382, 134, .82, feu(0, 0, 1))
    masque = VISIERE + p("M170 88H290", stroke="#ffb347", w=8, extra='stroke-opacity=".7"')
    suie = p("M96 220C110 214 120 226 134 218M100 244H124", stroke=NOIR, w=7, extra='stroke-opacity=".5"')
    bidon = ovale(410, 458, 70, 10, "#000", extra='fill-opacity=".4"') + boite(356, 356, 108, 100, "#c51111", 11, 10) + p("M376 356V334H426V356", w=11) + p("M464 366L496 334", w=22) + p("M464 366L496 334", stroke="#8b98a2", w=9) + p("M410 384C388 414 388 436 410 436C432 436 432 414 410 384Z", "#ffce3d", w=6)
    huile = p("M480 470C540 440 700 446 744 462C770 480 640 494 560 490C510 488 470 486 480 470Z", "#15181d", w=6) + p("M560 468H640", stroke="#6b7680", w=6)
    goutte = lambda x, y: p(f"M{x} {y}C{x - 14} {y + 22} {x - 14} {y + 36} {x} {y + 38}C{x + 14} {y + 36} {x + 14} {y + 22} {x} {y}Z", "#15181d", w=5, stroke="#ffb347")
    return (salle("#5a2412", "#26100a", "#ff8a3a", 300) + feu(80, 402, 1.3) + feu(716, 396, 1.05) + feu(480, 396, .8) + huile + perso(616, 456, .74, "vert", p("M84 80C100 40 140 22 182 22C220 22 250 40 262 72C240 66 236 100 220 96C206 92 204 66 190 70C170 76 176 120 158 118C140 116 146 78 128 80C112 82 110 104 98 102C86 100 82 90 84 80Z", "#15181d", w=8), flip=True)
            + goutte(560, 130) + goutte(616, 100) + goutte(672, 130) + perso(200, 456, .96, "orange", suie + torche + bras(COULEURS["orange"], 356, 220), visiere=masque) + bidon)


@role("taskito")
def _():
    bandeau = p("M76 70C130 46 230 44 278 68L280 92C220 70 130 72 72 98Z", "#fff", w=11) + rond(186, 66, 11, "#c51111") + p("M78 84C44 80 20 60 -10 66C6 90 40 108 80 98Z", "#fff", w=10)
    sueur = p("M320 40C306 66 306 80 318 84C332 82 332 66 320 40ZM30 40C16 66 16 80 28 84C42 82 42 66 30 40Z", "#7fd4ff", w=7)
    c = COULEURS["jaune"]
    cle = groupe(386, 120, 1, p("M-8 60V-20C-34 -34 -34 -66 -14 -80V-50H14V-80C34 -66 34 -34 8 -20V60C8 72 -8 72 -8 60Z", "#c9d3da", w=9), 30)
    balai = p("M-20 270L-70 60", w=22) + p("M-20 270L-70 60", stroke="#8a5a2c", w=11) + groupe(-74, 46, 1, p("M-34 0H34L44 -56H-44Z", "#ffce3d", w=9) + p("M-16 -6V-48M4 -6V-50M22 -6V-48", w=5), -13)
    pile = "".join(boite(536 + dx, 420 - 20 * i, 190, 22, col, 6, 3) + p(f"M{556 + dx} {431 - 20 * i}H{640 + dx}", stroke="#8b98a2", w=4) for i, (dx, col) in enumerate(zip((0, 8, -6, 4, 12, -8, 2, 10, -4, 6), ["#f7f4ea", "#e9e2cc"] * 5)))
    feuilles = liste(630, 146, .9, 7, 9, 6, "#49d46a") + liste(500, 82, .6, 4, 4, -12) + groupe(740, 70, .8, boite(-28, -36, 56, 72, "#f7f4ea", 7, 4) + p("M-14 -14H14M-14 2H14M-14 18H4", stroke="#8b98a2", w=5), 24)
    return (salle("#5a5a2a", "#2a2a12", "#fff08a", 560) + pile + feuilles
            + perso(248, 456, .92, "jaune", bandeau + sueur + cle + bras(c, 370, 180), balai + p("M96 226L-20 210", w=62) + p("M96 226L-20 210", stroke=c[1], w=38)))


@role("hitman")
def _():
    lunette = '<defs><clipPath id="lunette"><circle cx="540" cy="220" r="176"/></clipPath></defs>'
    vue = (f'<g clip-path="url(#lunette)">' + salle("#3b4d7a", "#1d2744", "#c9b2ff", 540) + perso(540, 400, .86, "violet") + perso(400, 380, .5, "vert") + "</g>")
    reticule = rond(540, 220, 176, "none", 30) + rond(540, 220, 176, "none", 8, "#56636f") + p("M364 220H500M580 220H716M540 44V180M540 260V396", w=7) + rond(540, 220, 34, "none", 6, "#ff4b42") + rond(540, 220, 6, "#ff4b42") + "".join(p(f"M{540 - 12} {290 + 26 * i}H{540 + 12}", w=5) for i in range(4))
    cravate = p("M130 180L200 250L262 176L276 210V300H92L78 206Z", "#15181d", w=11) + p("M166 196L200 246L232 190Z", "#fff", w=7) + p("M194 204H212L208 220L220 276L204 298L186 276L198 220Z", "#c51111", w=7)
    lunettes = VISIERE + p("M150 94H298V116C298 142 270 146 250 140C236 136 234 122 230 112C224 124 218 142 196 144C168 146 150 136 150 114Z", "#12161a", w=8) + p("M166 102H188M242 102H264", stroke="#fff", w=6, extra='stroke-opacity=".6"')
    oreillette = rond(134, 128, 13, "#8b98a2", 7) + p("M130 140C116 160 126 176 114 190", w=7)
    fusil = groupe(262, 268, 1, p("M-150 -8L-60 -14V16L-84 20L-150 46Z", "#7a4a22", w=11) + boite(-64, -16, 150, 32, "#8b98a2", 11, 5) + boite(84, -8, 92, 15, "#56636f", 10, 4) + boite(166, -14, 28, 27, "#3b434b", 9, 5) + boite(-34, -50, 96, 25, "#56636f", 10, 9) + p("M-14 -20V-26M40 -20V-26", w=11) + p("M4 20L-8 58H16L24 20Z", "#56636f", w=9), -7)
    return (fond("#2b2540", "#40335e") + lueur(540, 220, 360, "#9a5bf0", .5) + lunette + vue + reticule + plancher("#1a162a", 430)
            + perso(176, 462, .9, "noir", cravate + p(CORPS, w=13) + oreillette + fusil + bras(COULEURS["noir"], 266, 292, (190, 262)), visiere=lunettes))


@role("cupid")
def _():
    def coeur(x, y, s, fill="#ff4f93", angle=0, w=9):
        return groupe(x, y, s, p("M0 34C-46 4 -44 -34 -20 -36C-8 -37 -2 -28 0 -20C2 -28 8 -37 20 -36C44 -34 46 4 0 34Z", fill, w=w) + p("M-25 -18C-24 -25 -20 -27 -15 -27", stroke="#fff", w=6, extra='stroke-opacity=".7"'), angle)
    c = COULEURS["blanc"]
    aile = p("M78 190C20 90 -70 70 -128 104C-112 124 -100 130 -84 134C-112 146 -120 160 -122 178C-96 184 -82 180 -66 176C-84 194 -88 208 -84 226C-30 246 40 240 84 226Z", "#fff", w=13) + p("M-62 130C-20 130 20 150 48 180M-50 176C-10 170 20 184 46 204", stroke="#c6d2ea", w=8)
    aureole = ovale(180, -18, 74, 18, "none", 22) + ovale(180, -18, 74, 18, "none", 10, "#ffce3d")
    arc = (p("M392 62C470 120 470 276 392 334", w=28) + p("M392 62C470 120 470 276 392 334", stroke="#e0b040", w=14) + p("M392 62L330 198L392 334", stroke="#fff", w=5)
           + p("M318 198H478", w=18) + p("M318 198H478", stroke="#9a6a35", w=8) + coeur(494, 198, .72, angle=-90) + p("M334 198L314 182M334 198L314 214", stroke="#ff8fbd", w=8))
    amoureux = (perso(584, 436, .53, "rouge") + perso(704, 436, .53, "bleu", flip=True)
                + coeur(644, 168, 1.35) + coeur(560, 112, .6, "#ff8fbd", -14) + coeur(728, 122, .7, "#ff8fbd", 12))
    return (salle("#7a2f5c", "#351228", "#ff9ccb", 630) + lueur(630, 240, 260, "#ff7ab8", .55) + amoureux
            + coeur(60, 70, .55, "#ff8fbd", -12) + coeur(400, 56, .45, "#ff8fbd", 10) + perso(206, 462, .84, "blanc", aureole + arc + bras(c, 372, 204), aile))


# ================================================================ Add-ons

@role("tiebreaker")
def _():
    plateau = lambda x, y: p(f"M{x} 118L{x - 86} {y}M{x} 118L{x + 86} {y}", w=8) + p(f"M{x - 104} {y}H{x + 104}C{x + 90} {y + 48} {x - 90} {y + 48} {x - 104} {y}Z", "#e0b040", w=11)
    pied = p("M380 110H404V410H380Z", "#e0b040", w=11) + p("M300 410H484L510 444H274Z", "#c98a1a", w=11) + p("M176 118H608", w=36) + p("M176 118H608", stroke="#e0b040", w=16) + rond(392, 112, 30, "#ffe27a", 11)
    votes = lambda x, y, n, c: "".join(groupe(x + (i - (n - 1) / 2) * 50, y, 1, boite(-21, -60, 42, 56, "#fff", 7, 4) + rond(0, -32, 11, c, 4), (i - (n - 1) / 2) * 6) for i in range(n))
    return (salle("#5e4a1c", "#2a200c", "#ffe08a") + votes(176, 262, 3, "#1f45e0") + votes(608, 262, 3, "#c51111") + plateau(176, 262) + plateau(608, 262) + pied
            + perso(176, 448, .44, "bleu") + perso(608, 448, .44, "rouge", flip=True)
            + lueur(392, 60, 120, "#fff", .5) + perso(392, 474, .5, "blanc", groupe(176, -16, 1.5, p(ETOILE, "#ffce3d", w=8)))
            + groupe(500, 66, 1, boite(-28, -34, 56, 68, "#fff", 8, 5) + coche(0, 0, .8), 14) + p("M440 84C454 74 462 72 468 72", stroke="#fff", w=6, extra='stroke-dasharray="6 10"'))


@role("bait")
def _():
    hamecon = p("M286 -20V150C286 244 160 244 160 156", w=30) + p("M160 122L128 178H176Z", "#c9d3da", w=9) + p("M286 -20V150C286 244 160 244 160 160", stroke="#c9d3da", w=15)
    alarme = p("M618 60C570 60 558 100 556 140L540 164H696L680 140C678 100 666 60 618 60Z", "#ffce3d", w=11) + rond(618, 178, 15, "#e0862a", 9) + rond(618, 52, 12, "#e0862a", 8) + p("M520 70C500 90 496 120 504 144M716 70C736 90 740 120 732 144M494 50C466 80 460 124 472 160M742 50C770 80 776 124 764 160", stroke="#ffce3d", w=9)
    surprise = groupe(392, 128, 1, p("M0 -52V6", w=34) + p("M0 -52V6", stroke="#ff4b42", w=19) + rond(0, 36, 14, "#ff4b42", 8))
    tueur = perso(600, 446, .74, "rouge", groupe(340, 214, 1.1, COUTEAU, 30) + bras(COULEURS["rouge"], 326, 250), flip=True, visiere=VISIERE + rond(206, 114, 12, "#fff", 5) + rond(262, 114, 12, "#fff", 5) + rond(206, 114, 4, NOIR) + rond(262, 114, 4, NOIR))
    return salle("#1f5a6e", "#0f2c38", "#8ae8ff", 240) + lueur(220, 380, 230, "#ffe08a", .5) + groupe(0, -14, 1, alarme) + hamecon + cadavre(220, 446, .92, "orange") + tueur + surprise


OMBRE = '<defs><radialGradient id="vignette" cx=".5" cy=".46" r=".75"><stop offset=".6" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity=".5"/></radialGradient></defs><rect width="784" height="500" fill="url(#vignette)"/>'

if __name__ == "__main__":
    choix = sys.argv[1:] or list(R)
    dossier = os.path.join(os.path.dirname(os.path.abspath(__file__)), "build")
    os.makedirs(dossier, exist_ok=True)
    json.dump({k: f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" style="display:block">{R[k]()}{OMBRE}</svg>' for k in choix},
              open(os.path.join(dossier, "pages.json"), "w", encoding="utf-8"), ensure_ascii=False)
    print(len(choix), "illustrations")
