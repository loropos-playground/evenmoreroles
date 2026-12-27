"""Briques communes aux illustrations : personnages, décors et accessoires, en SVG sur un cadre de 784 x 500."""
import math
import random

W, H, SOL = 784, 500, 420
NOIR = "#0a1013"
CORPS = "M70 330V140C70 60 120 20 180 20C245 20 280 65 280 140V330C280 352 262 360 240 360C218 360 205 352 205 330V288H150V330C150 352 135 360 112 360C88 360 70 352 70 330Z"
SAC = "M92 125H52C34 125 24 138 24 156V250C24 270 34 282 52 282H92Z"
COULEURS = {
    "rouge": ("#c51111", "#7a0838"), "bleu": ("#1f45e0", "#0d1c96"), "vert": ("#16903a", "#0a4d2e"),
    "rose": ("#ed54ba", "#ab2bad"), "orange": ("#ef7d0d", "#b43e15"), "jaune": ("#f5e84f", "#c38823"),
    "noir": ("#444d55", "#23262e"), "blanc": ("#dde6f3", "#8c9cc4"), "violet": ("#7a3bd0", "#43208a"),
    "marron": ("#7d5324", "#5a2a16"), "cyan": ("#38f0d8", "#1f9db3"), "citron": ("#58e83f", "#1a9c42"),
    "gris": ("#8c9aa6", "#56636f"),
}


def p(d, fill="none", stroke=NOIR, w=0, extra=""):
    trait = f'stroke="{stroke}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round"' if w else ""
    return f'<path d="{d}" fill="{fill}" {trait} {extra}/>'


def rond(x, y, r, fill, w=0, stroke=NOIR, extra=""):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{fill}" stroke="{stroke}" stroke-width="{w}" {extra}/>'


def ovale(x, y, rx, ry, fill, w=0, stroke=NOIR, extra=""):
    return f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="{fill}" stroke="{stroke}" stroke-width="{w}" {extra}/>'


def boite(x, y, w, h, fill, t=0, r=0, stroke=NOIR, extra=""):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fill}" stroke="{stroke}" stroke-width="{t}" {extra}/>'


def groupe(x, y, s, contenu, angle=0, flip=False, extra=""):
    return f'<g transform="translate({x} {y}) rotate({angle}) scale({-s if flip else s} {s})" {extra}>{contenu}</g>'


def texte(x, y, t, taille, fill="#fff", ancre="middle", contour=0):
    c = f'stroke="{NOIR}" stroke-width="{contour}" paint-order="stroke" stroke-linejoin="round"' if contour else ""
    return f'<text x="{x}" y="{y}" font-family="Barlow Condensed" font-weight="700" font-size="{taille}" fill="{fill}" text-anchor="{ancre}" {c}>{t}</text>'


VISIERE = (p("M186 84H254C282 84 298 98 298 119C298 141 282 154 254 154H186C160 154 146 141 146 119C146 98 160 84 186 84Z", "#5f8ea0", w=13)
           + p("M196 95H256C276 95 286 104 286 115C286 126 274 131 256 131H200C180 131 170 125 170 114C170 103 180 95 196 95Z", "#a9d8e6")
           + p("M222 104H258", stroke="#fff", w=9))


def bras(c, x, y, depuis=(236, 226)):
    """Bras court terminé par une main, du corps vers (x, y)."""
    clair, sombre = c
    d = f"M{depuis[0]} {depuis[1]}L{x} {y}"
    return p(d, stroke=NOIR, w=62) + p(d, stroke=sombre, w=38) + p(d, stroke=clair, w=24, extra='transform="translate(-3 -5)"')


def perso(x, y, s, couleur, dessus="", dessous="", flip=False, visiere=VISIERE, angle=0, ombre=True, sac=True):
    """Un personnage dont les pieds sont posés en (x, y). dessus et dessous sont dessinés dans son repère."""
    c, d = COULEURS[couleur] if isinstance(couleur, str) else couleur
    corps = (dessous + (p(SAC, d, w=13) if sac else "") + p(CORPS, d)
             + p("M84 262V140C84 66 126 32 182 32C238 32 268 70 268 140V210C240 250 150 268 84 262Z", c)
             + p("M104 150C104 92 132 58 168 50", stroke="#fff", w=12, extra='stroke-opacity=".22"')
             + p(CORPS, w=13) + visiere + dessus)
    sol = ovale(x, y - 1, 118 * s, 15 * s, "#000", extra='fill-opacity=".38"') if ombre else ""
    return sol + groupe(x, y, s, f'<g transform="translate(-175 -358)">{corps}</g>', angle, flip)


def cadavre(x, y, s, couleur):
    c, d = COULEURS[couleur]
    g = (p("M-104 0V-96C-104 -112 -92 -120 -76 -120H92C106 -120 106 -100 106 -90V-24C106 -4 94 0 78 0C60 0 50 -6 50 -24V-52H-20V-24C-20 -6 -34 0 -60 0Z", d, w=13)
         + p("M-90 -112H96V-82C40 -70 -40 -70 -90 -78Z", c)
         + ovale(6, -116, 92, 22, "#8e1420", 11)
         + boite(-10, -178, 30, 66, "#f1ead6", 10, 8) + rond(-8, -184, 17, "#f1ead6", 10) + rond(20, -184, 17, "#f1ead6", 10)
         + boite(-4, -176, 18, 60, "#f1ead6"))
    return ovale(x, y, 130 * s, 16 * s, "#000", extra='fill-opacity=".4"') + groupe(x, y, s, g)


# ---------------------------------------------------------------- décors

_n = 0


def lueur(x, y, r, couleur, force=0.9):
    global _n
    _n += 1
    return (f'<defs><radialGradient id="l{_n}" cx="{x}" cy="{y}" r="{r}" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="{couleur}" stop-opacity="{force}"/>'
            f'<stop offset="1" stop-color="{couleur}" stop-opacity="0"/></radialGradient></defs><rect width="{W}" height="{H}" fill="url(#l{_n})"/>')


def fond(haut, bas):
    global _n
    _n += 1
    return (f'<defs><linearGradient id="f{_n}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{haut}"/><stop offset="1" stop-color="{bas}"/></linearGradient></defs>'
            f'<rect width="{W}" height="{H}" fill="url(#f{_n})"/>')


def salle(mur="#2c5650", sol="#16302c", lumiere="#7ad0bd", cx=392, joints=(150, 392, 634)):
    """Pièce du vaisseau : panneaux, rivets et sol."""
    o = fond(mur, mur) + lueur(cx, 210, 430, lumiere, 0.45)
    for x in joints:
        o += p(f"M{x} 0V{SOL - 30}", stroke="#000", w=4, extra='stroke-opacity=".35"') + p(f"M{x + 4} 0V{SOL - 30}", stroke="#fff", w=2, extra='stroke-opacity=".08"')
        for y in (40, 150, 180, 350):
            o += rond(x - 14, y, 4, "#000", extra='fill-opacity=".3"') + rond(x + 18, y, 4, "#000", extra='fill-opacity=".3"')
    o += p(f"M0 165H{W}", stroke="#000", w=4, extra='stroke-opacity=".35"')
    return o + plancher(sol)


def plancher(sol, y=SOL - 30):
    return (boite(0, y, W, H - y, sol) + p(f"M0 {y}H{W}", stroke=NOIR, w=7)
            + "".join(p(f"M{392 + (x - 392) * 0.8} {y}L{392 + (x - 392) * 1.5} {H}", stroke="#000", w=3, extra='stroke-opacity=".3"') for x in range(-200, 1000, 150)))


def etoiles(n=50, bas=380, graine=1):
    r = random.Random(graine)
    return "".join(rond(r.randint(5, W), r.randint(5, bas), r.choice([1.2, 1.8, 2.6]), "#fff", extra=f'fill-opacity="{r.choice([.4, .7, 1])}"') for _ in range(n))


def table(y=430, rx=330, ry=70, haut="#4f7d8c"):
    """Table de réunion, vue de face."""
    return (ovale(392, y + 26, rx, ry, "#1d3640", 9) + ovale(392, y, rx, ry, haut, 9)
            + ovale(392, y - 4, rx - 34, ry - 18, "#fff", extra='fill-opacity=".10"')
            + ovale(392, y - 6, 40, 13, "#8e1420", 6) + ovale(392, y - 12, 30, 9, "#ff4b42", 5))


def faisceau(x, y, x1, x2, bas, couleur="#fff6c8", force=0.28):
    return p(f"M{x - 10} {y}L{x1} {bas}H{x2}L{x + 10} {y}Z", couleur, extra=f'fill-opacity="{force}"')


# ---------------------------------------------------------------- accessoires

def bulle(x, y, w, h, contenu, vers=(0, 0), fill="#fff"):
    """Bulle de pensée centrée en (x, y), avec ses petits ronds vers un personnage."""
    o = ""
    for i, t in enumerate((0.35, 0.68)):
        o += rond(x + (vers[0] - x) * (0.42 + t * 0.55), y + (vers[1] - y) * (0.42 + t * 0.55), 13 - 5 * i, fill, 6)
    n = 9
    pts = [(x + math.cos(a) * w * 0.40, y + math.sin(a) * h * 0.34) for a in (2 * math.pi * i / n for i in range(n))]
    r = min(w, h) * 0.24
    o += "".join(rond(a, b, r, NOIR) for a, b in pts) + ovale(x, y, w * 0.42, h * 0.38, NOIR)
    o += "".join(rond(a, b, r - 6, fill) for a, b in pts) + ovale(x, y, w * 0.42, h * 0.38, fill)
    return o + contenu


def fleche(x, y, angle, s=1, fill="#ff4b42"):
    return groupe(x, y, s, p("M-36 -13H6V-34L46 0L6 34V13H-36Z", fill, w=8), angle)


def croix(x, y, s, fill="#c05bff"):
    return groupe(x, y, s, p("M-24 -24L24 24M24 -24L-24 24", stroke=NOIR, w=26) + p("M-24 -24L24 24M24 -24L-24 24", stroke=fill, w=13))


def coche(x, y, s, fill="#49d46a"):
    return groupe(x, y, s, p("M-20 0L-6 16L22 -18", stroke=NOIR, w=22) + p("M-20 0L-6 16L22 -18", stroke=fill, w=11))


def viseur(x, y, r, fill="#ff4b42", w=7):
    d = f"M{x - r * 1.35} {y}H{x - r * .45}M{x + r * .45} {y}H{x + r * 1.35}M{x} {y - r * 1.35}V{y - r * .45}M{x} {y + r * .45}V{y + r * 1.35}"
    return (rond(x, y, r, "none", w + 8) + p(d, w=w + 8) + rond(x, y, r, "none", w, fill) + p(d, stroke=fill, w=w) + rond(x, y, w * .9, fill))


def chrono(x, y, r, part, fill="#ff4b42", cadran="#f3f0e4"):
    """Chronomètre ; part est la fraction de temps encore remplie."""
    a = 2 * math.pi * part
    ex, ey = x + math.sin(a) * r * .8, y - math.cos(a) * r * .8
    grand = 1 if part > .5 else 0
    traits = "".join(p(f"M{x + math.sin(t) * r * .82:.1f} {y - math.cos(t) * r * .82:.1f}L{x + math.sin(t) * r * .68:.1f} {y - math.cos(t) * r * .68:.1f}", w=max(3, r * .05))
                     for t in (math.pi * i / 6 for i in range(12)))
    return (boite(x - r * .16, y - r * 1.34, r * .32, r * .34, "#8b98a2", r * .08, 3) + rond(x, y, r, "#8b98a2", r * .1) + rond(x, y, r * .84, cadran, r * .06)
            + p(f"M{x} {y}V{y - r * .8}A{r * .8} {r * .8} 0 {grand} 1 {ex:.1f} {ey:.1f}Z", fill, extra='fill-opacity=".85"') + traits
            + p(f"M{x} {y}L{ex:.1f} {ey:.1f}", w=r * .08) + rond(x, y, r * .09, NOIR))


COUTEAU = p("M0 0L16 -92C40 -78 46 -40 34 4Z", "#dfe8ee", w=9) + p("M14 -80C22 -50 22 -26 16 0", stroke="#fff", w=6) + boite(-10, 0, 54, 15, "#6b7680", 8, 4) + boite(4, 14, 26, 50, "#5b3420", 8, 6)
ETOILE = "M0 -30L9 -10L30 -8L14 7L19 29L0 17L-19 29L-14 7L-30 -8L-9 -10Z"
CRANE = (p("M-30 6C-38 -34 -16 -46 0 -46C16 -46 38 -34 30 6L16 12V28H-16V12Z", "#f1ead6", w=8) + rond(-13, -10, 9, NOIR) + rond(13, -10, 9, NOIR) + p("M-5 28V16M5 28V16", w=5))


def carte(x, y, s, fill, symbole, angle=0):
    """Carte de rôle avec un symbole au centre."""
    return groupe(x, y, s, boite(-44, -62, 88, 124, "#f3f0e4", 9, 12) + boite(-32, -50, 64, 100, fill, 0, 7) + symbole, angle)


def liste(x, y, s, faites, total, angle=0, couleur="#49d46a"):
    """Presse-papiers dont les premières lignes sont cochées."""
    g = boite(-62, -84, 124, 172, "#9a6a35", 9, 10) + boite(-50, -68, 100, 146, "#f7f4ea", 5, 4) + boite(-24, -96, 48, 24, "#8b98a2", 7, 6)
    pas = 132 / total
    for i in range(total):
        yy = -56 + pas * i + pas / 2
        g += boite(-40, yy - 8, 16, 16, "#fff", 4, 3) + p(f"M-14 {yy}H38", stroke="#8b98a2", w=6)
        if i < faites:
            g += p(f"M-38 {yy}L-32 {yy + 7}L-20 {yy - 11}", stroke=couleur, w=7)
    return groupe(x, y, s, g, angle)
