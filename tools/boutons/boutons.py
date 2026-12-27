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


# ================================================================ style des boutons de pouvoir
# Autocollant : un sujet en gris sur une forme rouge, détouré en blanc puis en noir.

TRAIT = "#2a2d32"
ROUGE, ROUGE_SOMBRE = "#f5140f", "#a80d10"
CLAIR = ("#e6ecee", "#b3bcc1", "#7f898f")
SOMBRE = ("#767c82", "#53585e", "#3a3e43")
_n = 0


def autocollant(contenu):
    """Le contour suit la silhouette de tout le contenu."""
    return ('<defs><filter id="autocollant" x="-20%" y="-20%" width="140%" height="140%" color-interpolation-filters="sRGB">'
            '<feGaussianBlur in="SourceAlpha" stdDeviation="3.6" result="a"/><feComponentTransfer in="a" result="b"><feFuncA type="linear" slope="14" intercept="-.6"/></feComponentTransfer>'
            '<feGaussianBlur in="SourceAlpha" stdDeviation="6.6" result="c"/><feComponentTransfer in="c" result="d"><feFuncA type="linear" slope="22" intercept="-.7"/></feComponentTransfer>'
            '<feFlood flood-color="#fff"/><feComposite in2="b" operator="in" result="blanc"/><feFlood flood-color="#0b0c0e"/><feComposite in2="d" operator="in" result="noir"/>'
            '<feMerge><feMergeNode in="noir"/><feMergeNode in="blanc"/><feMergeNode in="SourceGraphic"/></feMerge></filter></defs>'
            + groupe(9, 9, .93, f'<g filter="url(#autocollant)">{contenu}</g>'))


def volume(d, tons, ombre, w=10, reflet=""):
    """Forme peinte à plat : ton clair, ombre découpée par la forme, puis trait épais."""
    global _n
    _n += 1
    return (f'<clipPath id="v{_n}"><path d="{d}"/></clipPath>' + p(d, tons[0]) + f'<g clip-path="url(#v{_n})">{p(ombre, tons[1])}{reflet}</g>' + p(d, stroke=TRAIT, w=w))


def eclat(x, y, s, angle=-14, fill=ROUGE):
    """Reflet rouge dans la visière, comme dans l'œil d'un tueur."""
    d = "M0 -62C3 -18 7 -10 30 0C7 9 3 18 0 62C-3 18 -7 9 -30 0C-7 -10 -3 -18 0 -62Z"
    return groupe(x, y, s, p(d, stroke="#fff", w=8) + p(d, fill), angle)


def tete(x, y, s, tons, angle=0, dessus="", visiere=CLAIR, flip=False, brillant=True):
    """Buste de personnage, tourné vers la droite."""
    corps = "M-74 170V-6C-74 -78 -36 -112 10 -112C60 -112 88 -74 88 -8V170Z"
    sac = "M-66 -12H-92C-108 -12 -116 0 -116 16V120C-116 134 -108 142 -92 142H-66Z"
    vitre = "M6 -54C44 -66 98 -62 108 -38C114 -14 102 8 74 13C44 18 14 16 -2 4C-18 -10 -14 -46 6 -54Z"
    g = (volume(sac, (tons[1], tons[2]), "M-120 60H-60V150H-120Z")
         + volume(corps, tons, "M-80 -120H-30C-60 -60 -60 40 -30 180H-80ZM-40 60C10 84 60 80 100 50V180H-40Z", reflet=p("M-18 -84C-4 -96 18 -98 34 -90", stroke="#fff", w=9, extra='stroke-opacity=".55"'))
         + volume(vitre, (visiere[0], visiere[1]), "M-20 -30C20 -8 80 -8 120 -30V30H-20Z", reflet=p("M26 -42C44 -47 62 -47 76 -43", stroke="#fff", w=9) if brillant else ""))
    return groupe(x, y, s, g + dessus, angle, flip)


def coupe(contenu, y=208):
    """Coupe le bas d'un buste en arrondi, pour qu'il reste dans la forme rouge."""
    global _n
    _n += 1
    d = f"M-60 -60H320V{y - 34}C230 {y + 12} 30 {y + 12} -60 {y - 34}Z"
    return f'<clipPath id="v{_n}"><path d="{d}"/></clipPath><g clip-path="url(#v{_n})">{contenu}</g>'


BOUFFEES = p("M34 200C36 176 66 172 78 190C88 168 120 168 130 188C142 168 172 170 180 190C194 174 222 180 222 202C220 230 170 236 128 236C84 236 36 230 34 200Z", ROUGE)
CROIX = "M-9 -62L0 -76L9 -62L7 -32L36 -35L50 -26L36 -17L7 -20L10 48L0 78L-10 48L-7 -20L-36 -17L-50 -26L-36 -35L-7 -32Z"


# ================================================================ boutons de pouvoir, au nom du rôle
# Le jeu écrit le nom du pouvoir sur le bas du bouton : rien d'important sous y = 200.


@image("buttons/sheriff")
def _():
    # Un revolver sur l'étoile du shérif.
    pointes = [(128 + math.cos(a) * r, 126 + math.sin(a) * r) for a, r in ((-math.pi / 2 + i * math.pi / 5, 116 if i % 2 == 0 else 62) for i in range(10))]
    etoile = p("M" + "L".join(f"{x:.0f} {y:.0f}" for x, y in pointes) + "Z", ROUGE, ROUGE, 16) + "".join(rond(x, y, 15, ROUGE) for x, y in pointes[::2])
    ombre = p("M" + "L".join(f"{128 + (x - 128) * .8:.0f} {126 + (y - 126) * .8:.0f}" for x, y in pointes) + "Z", stroke=ROUGE_SOMBRE, w=7)
    crosse = volume("M-84 -6L-40 -2L-46 34C-48 56 -60 82 -66 92C-74 102 -108 94 -110 82C-108 58 -102 22 -84 -6Z", SOMBRE, "M-120 40L-40 60V110H-120Z", reflet=p("M-78 14L-92 70", stroke="#a5abb0", w=7))
    gachette = p("M-34 8C-34 46 6 44 6 6", stroke=TRAIT, w=11) + p("M-20 6C-20 20 -14 26 -8 28", stroke=TRAIT, w=9)
    canon = volume("M-92 -14C-88 -44 -70 -50 -50 -50H108V-14H34V8H-60C-78 10 -92 4 -92 -14Z", CLAIR, "M-100 -22H120V20H-100Z", reflet=p("M-46 -39H100", stroke="#fff", w=6))
    chien = volume("M-80 -38L-100 -66L-74 -70L-58 -46Z", (CLAIR[1], CLAIR[2]), "M-100 -56H-50V-30H-100Z", 9)
    barillet = volume("M-34 -56H14C22 -56 26 -50 26 -42V2C26 10 22 16 14 16H-34C-42 16 -46 10 -46 2V-42C-46 -50 -42 -56 -34 -56Z", CLAIR, "M-60 -14H40V30H-60Z") + p("M-32 -36H12M-32 -20H12M-32 -4H12", stroke=TRAIT, w=7)
    guidon = p("M88 -50L98 -64H106V-50Z", TRAIT, TRAIT, 6)
    return autocollant(etoile + ombre + groupe(126, 128, 1, gachette + chien + crosse + guidon + canon + barillet, -16))


@image("buttons/witch")
def _():
    # Le chapeau de la Sorcière, et sa croix sur la visière.
    fumee = p("M20 196C-2 176 6 140 32 134C16 104 40 72 68 82C74 44 120 30 146 48C176 26 222 44 220 82C250 90 258 128 236 146C256 170 242 206 212 208C180 236 60 234 20 196Z", ROUGE) + p("M36 188C24 176 26 158 42 152M222 160C234 174 228 190 214 194M206 72C212 82 212 90 206 98", stroke=ROUGE_SOMBRE, w=8)
    chapeau = (volume("M-62 -58C-44 -112 -30 -160 -74 -196C-22 -204 40 -160 82 -66Z", SOMBRE, "M-90 -210H-20C-20 -160 -30 -100 -30 -50H-90Z", reflet=p("M-20 -176C10 -156 32 -124 46 -96", stroke="#a5abb0", w=8))
               + volume("M-60 -88C-20 -74 40 -76 74 -92L86 -64C40 -44 -30 -42 -70 -56Z", (ROUGE, ROUGE_SOMBRE), "M-80 -70C-20 -56 40 -58 90 -74V-40H-80Z", 9)
               + volume("M-128 -44C-60 -76 90 -84 146 -58C156 -50 150 -36 136 -34C60 -22 -40 -18 -116 -24C-134 -26 -138 -38 -128 -44Z", SOMBRE, "M-140 -36C-40 -34 60 -40 160 -52V-10H-140Z"))
    croix = groupe(58, 6, .8, p(CROIX, stroke="#fff", w=13) + p(CROIX, ROUGE), 8)
    return autocollant(fumee + coupe(tete(120, 160, .82, CLAIR, -6, groupe(0, -20, .92, chapeau) + croix, SOMBRE, brillant=False), 224) + BOUFFEES)


@image("buttons/vampire")
def _():
    # Deux crocs sous une visière, dans le col d'une cape.
    cape = p("M128 214C96 214 58 204 30 226C40 190 24 176 4 164C22 142 18 88 12 26C44 40 66 62 76 90H180C190 62 212 40 244 26C238 88 234 142 252 164C232 176 216 190 226 226C198 204 160 214 128 214Z", ROUGE) + p("M28 52C46 82 48 130 42 170M228 52C210 82 208 130 214 170", stroke=ROUGE_SOMBRE, w=9)
    corps = volume("M52 212V108C52 48 88 18 128 18C168 18 204 48 204 108V212Z", SOMBRE, "M50 10H84C66 60 66 150 90 220H50Z")
    cheveux = p("M54 100C54 46 88 16 128 16C168 16 202 46 202 100C188 74 160 62 128 92C96 62 68 74 54 100Z", "#1d2024", TRAIT, 9) + p("M84 48C94 38 106 32 118 30", stroke="#6b7278", w=7)
    vitre = volume("M80 88C108 78 148 78 176 88C192 96 192 126 176 134C148 142 108 142 80 134C64 126 64 96 80 88Z", CLAIR, "M60 116C100 128 156 128 196 116V150H60Z", reflet=p("M88 100C98 97 108 96 116 96", stroke="#fff", w=8))
    bouche = p("M70 158C100 148 156 148 186 158C186 188 160 204 128 204C96 204 70 188 70 158Z", "#2b0508", TRAIT, 10)
    crocs = p("M80 157C92 152 104 151 114 151L98 200ZM142 151C152 151 164 152 176 157L158 200Z", "#fff", TRAIT, 7)
    return autocollant(cape + coupe(corps, 214) + vitre + cheveux + bouche + crocs + eclat(160, 110, .62, 12))


@image("buttons/penguin")
def _():
    # Le Pingouin emporte sa victime dans son bec.
    glace = p("M8 210L22 120L44 134L56 44L92 74L122 8L152 66L196 26L204 92L246 74L238 140L254 212C200 228 60 228 8 210Z", ROUGE) + p("M62 74L58 120M204 112L236 98M196 48L180 78", stroke=ROUGE_SOMBRE, w=8)
    corps = volume("M22 216V122C22 62 60 34 104 34C150 34 176 68 176 116C176 150 172 190 176 216Z", SOMBRE, "M20 30H56C40 80 40 160 56 220H20Z", reflet=p("M76 54C88 48 102 47 114 50", stroke="#a5abb0", w=8))
    face = volume("M84 100C98 66 158 66 174 100C182 142 166 176 126 176C86 176 68 136 84 100Z", CLAIR, "M80 130C110 156 150 154 180 130V180H80Z", 9)
    ventre = volume("M78 220C78 190 100 176 130 178C156 180 168 196 170 220Z", CLAIR, "M70 200H180V230H70Z", 9)
    oeil = p("M104 106L142 118C140 134 112 134 104 106Z", TRAIT) + p("M100 100L146 114", stroke=TRAIT, w=9) + rond(127, 121, 5, ROUGE)
    bec = volume("M142 124C166 110 200 116 222 140C200 150 170 152 146 148Z", CLAIR, "M136 137C170 143 200 142 226 138V156H136Z", 9)
    bas = volume("M146 148C170 152 188 153 202 150C190 166 162 170 148 162Z", (CLAIR[1], CLAIR[2]), "M140 156H220V170H140Z", 8)
    victime = tete(198, 178, .32, CLAIR, 20)
    return autocollant(glace + coupe(corps + ventre + face + oeil + bas + victime + bec, 222))


@image("buttons/thief")
def _():
    # Un visage masqué, et la carte de rôle qu'il vient de prendre.
    elan = p("M2 60C60 60 80 12 146 12C214 12 252 66 250 128C248 196 196 230 128 226C84 224 50 206 32 176L4 184L20 146L-4 138L18 112L-6 92L24 86Z", ROUGE) + p("M24 128H46M30 158H54M36 98H54", stroke=ROUGE_SOMBRE, w=9)
    bandeau = p("M-72 -44C-20 -66 60 -72 100 -56L112 -22C110 4 96 22 70 20C52 18 48 4 38 4C26 4 18 20 -4 18C-30 14 -60 12 -74 14Z", "#17191d", TRAIT, 8)
    noeud = p("M-74 -40L-122 -66L-112 -34L-134 -6L-74 4Z", "#17191d", TRAIT, 8)
    yeux = p("M-6 -34C10 -36 26 -28 32 -14C16 -6 -2 -12 -6 -34ZM54 -14C60 -30 78 -40 98 -40C96 -18 74 -4 54 -14Z", "#fff")
    carte_role = groupe(194, 164, .86, volume("M-38 -56H38C46 -56 50 -52 50 -44V44C50 52 46 56 38 56H-38C-46 56 -50 52 -50 44V-44C-50 -52 -46 -56 -38 -56Z", CLAIR, "M-60 10L60 -30V70H-60Z") + boite(-35, -41, 70, 82, ROUGE, 6, 5, TRAIT) + tete(-4, 16, .24, CLAIR), 14)
    pouce = groupe(14, 22, 1, volume("M124 186C122 168 134 158 148 162L172 172C184 180 178 196 166 194L148 204C134 208 124 200 124 186Z", SOMBRE, "M120 186H190V210H120Z", 9))
    return autocollant(elan + coupe(tete(104, 122, .84, SOMBRE, -4, noeud + bandeau + yeux + groupe(76, -22, .52, p("M0 -62C3 -18 7 -10 30 0C7 9 3 18 0 62C-3 18 -7 9 -30 0C-7 -10 -3 -18 0 -62Z", ROUGE), 12)), 224) + carte_role + pouce)


@image("buttons/deathtask")
def _():
    # Un gant qui désigne la victime, devant le chronomètre.
    cadran = boite(104, 0, 48, 30, ROUGE_SOMBRE, 0, 6) + rond(128, 126, 104, ROUGE) + rond(128, 126, 88, "none", 7, ROUGE_SOMBRE)
    crans = "".join(p(f"M{128 + math.sin(a) * 84:.0f} {126 - math.cos(a) * 84:.0f}L{128 + math.sin(a) * (66 if i % 3 == 0 else 74):.0f} {126 - math.cos(a) * (66 if i % 3 == 0 else 74):.0f}", stroke="#fff", w=8) for i, a in enumerate(math.pi * i / 6 for i in range(12)))
    manche = volume("M-122 -40H-74V48H-122Z", SOMBRE, "M-130 10H-70V60H-130Z")
    main = volume("M-82 -38C-60 -52 -20 -56 8 -50H84C104 -50 104 -16 84 -16H30C40 -10 40 6 30 10C38 18 36 32 26 36C28 48 18 56 6 56H-40C-62 56 -74 52 -82 44Z", CLAIR, "M-90 16C-40 30 0 16 20 -16H110V70H-90Z", reflet=p("M-20 -40H78", stroke="#fff", w=7))
    plis = p("M30 -16H-4M30 10H-8M26 36H-8", stroke=TRAIT, w=8) + p("M-44 -40C-30 -28 -14 -22 4 -22C14 -20 12 -4 0 -4C-20 -4 -38 -8 -50 -14", stroke=TRAIT, w=8)
    return autocollant(cadran + crans + groupe(134, 130, 1, manche + main + plis, -12))


@image("buttons/camouflager")
def _():
    # Trois silhouettes identiques, sans visage.
    nuage = p("M10 176C-8 140 16 108 40 110C36 66 72 44 98 54C116 14 172 16 184 54C216 46 236 76 226 104C254 112 262 156 240 178C250 206 222 226 196 216C160 236 90 236 60 216C34 224 6 206 10 176Z", ROUGE) + p("M26 172C18 158 22 142 32 134M230 130C240 142 240 156 232 166M172 38C178 44 180 50 180 58", stroke=ROUGE_SOMBRE, w=8)
    ton = (SOMBRE[1], SOMBRE[2], "#26292d")
    foule = tete(66, 150, .56, ton, -10, flip=True, visiere=SOMBRE) + tete(190, 150, .56, ton, 10, visiere=SOMBRE) + tete(122, 136, .8, CLAIR, visiere=("#1d2024", "#121417"), brillant=False)
    return autocollant(nuage + coupe(foule, 220) + BOUFFEES + texte(165, 142, "?", 72, "#fff"))


# ================================================================ boutons de réunion, au format du marteau du Juge


# Socle, côté, dessus et ombre portée : bleu comme le Juge, rouge pour un pouvoir d'Imposteur.
BLEU = ("#1f467c", "#3f7fce", "#5b9ff0", "#2f64ad")
TOUCHE_ROUGE = ("#6e0f14", "#b81d22", "#ee3f3f", "#97161c")


def touche(silhouette, trous="", tons=BLEU):
    """Touche en relief avec une silhouette blanche et son ombre portée. trous est peint avec la couleur de la touche."""
    ombre = "".join(groupe(i * 3, i * 4, 1, silhouette) for i in range(1, 6)).replace("#fff", tons[3])
    return (boite(6, 14, 244, 240, tons[0], 0, 58) + boite(6, 2, 244, 236, tons[1], 0, 58) + boite(17, 13, 222, 214, tons[2], 9, 48, "#fff")
            + ombre + silhouette + trous)


def deviner(tons):
    d = "M128 30V54M128 186V210M38 120H62M194 120H218"
    return touche(rond(128, 120, 60, "none", 19, "#fff") + p(d, stroke="#fff", w=19) + groupe(128, 118, .95, p("M-17 -13C-17 -36 19 -36 19 -12C19 2 1 2 1 15", stroke="#fff", w=14) + rond(1, 35, 9, "#fff")), tons=tons)


@image("buttons/guess")
def _():
    return deviner(BLEU)


@image("buttons/evil-guess")
def _():
    return deviner(TOUCHE_ROUGE)


@image("buttons/recruit")
def _():
    corps = p("M58 194V100C58 58 80 38 110 38C140 38 160 58 160 100V194C160 204 122 204 122 194V172H98V194C98 204 58 204 58 194Z", "#fff", "#fff", 8) + p("M58 92H50C40 92 36 98 36 106V146C36 154 40 160 50 160H58Z", "#fff", "#fff", 8)
    plus = p("M190 116V180M158 148H222", stroke="#fff", w=22)
    return touche(corps + plus, p("M112 74H150C166 74 170 104 150 106H112C94 104 94 76 112 74Z", TOUCHE_ROUGE[1]) + p("M190 116V180M158 148H222", stroke=TOUCHE_ROUGE[1], w=44) + plus, tons=TOUCHE_ROUGE)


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


@image("icons/mark")
def _():
    return groupe(128, 126, 1.5, p(CROIX, w=26) + p(CROIX, "#a63bff", "#a63bff", 6) + p("M0 -62V-34M-32 -27H-8", stroke="#e6b8ff", w=5))


@image("icons/oil")
def _():
    flamme = p("M128 14C152 60 214 96 206 166C200 218 166 242 128 242C90 242 56 218 50 166C44 128 66 108 80 82C88 98 94 104 102 106C98 66 108 38 128 14Z", "#f0641a", w=18)
    return flamme + groupe(128, 176, 1.15, p(GOUTTE, "#23262e", w=12)) + p("M112 178C110 194 114 204 122 208", stroke="#8b98a2", w=8)


@image("icons/sabotage")
def _():
    return p("M128 20L244 226H12Z", "#ff4b42", w=22) + p("M128 92V150", stroke="#fff", w=26) + rond(128, 190, 15, "#fff")


@image("icons/bell")
def _():
    return rond(128, 210, 24, "#e0862a", 14) + p("M128 30C70 30 58 84 56 134L30 186H226L200 134C198 84 186 30 128 30Z", "#ffce3d", w=18) + rond(128, 28, 16, "#e0862a", 12) + p("M84 132C86 92 94 72 112 62", stroke="#fff3b8", w=12)


if __name__ == "__main__":
    choix = sys.argv[1:] or list(IMAGES)
    os.makedirs(os.path.join(ICI, "build"), exist_ok=True)
    json.dump({k: f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="-12 -12 280 280" width="100%" height="100%" style="display:block">{IMAGES[k]}</svg>' for k in choix},
              open(os.path.join(ICI, "build/pages.json"), "w", encoding="utf-8"), ensure_ascii=False)
    print(len(choix), "images")
