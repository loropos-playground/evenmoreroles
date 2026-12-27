"""Dessine les décors de l'écran d'accueil : une page HTML par rôle, rendue ensuite par rendu.js.

    python3 decors.py && node rendu.js && python3 blanc.py      (images dans assets/home/)
"""
import json
import math
import os
import random

SORTIE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "build")
BODY='M70 330V140C70 60 120 20 180 20C245 20 280 65 280 140V330C280 352 262 360 240 360C218 360 205 352 205 330V288H150V330C150 352 135 360 112 360C88 360 70 352 70 330Z'
PACK='M92 125H52C34 125 24 138 24 156V250C24 270 34 282 52 282H92Z'
def bean(c,d,o='#0a1413'):
    return f'<path d="{PACK}" fill="{d}" stroke="{o}" stroke-width="13" stroke-linejoin="round"></path><path d="{BODY}" fill="{d}"></path><path d="M84 262V140C84 66 126 32 182 32C238 32 268 70 268 140V210C240 250 150 268 84 262Z" fill="{c}"></path><path d="{BODY}" fill="none" stroke="{o}" stroke-width="13" stroke-linejoin="round"></path><path d="M186 84H254C282 84 298 98 298 119C298 141 282 154 254 154H186C160 154 146 141 146 119C146 98 160 84 186 84Z" fill="#5f8ea0" stroke="{o}" stroke-width="13"></path><path d="M196 95H256C276 95 286 104 286 115C286 126 274 131 256 131H200C180 131 170 125 170 114C170 103 180 95 196 95Z" fill="#a9d8e6"></path><path d="M222 104H258" stroke="#ffffff" stroke-width="9" stroke-linecap="round"></path>'

# Ombres : formes ajoutées, puis découpes de lumière.
SH={ # ombre : formes ajoutées, puis découpes de lumière
'Vampire':('M84 238C40 200 -4 130 -30 30C-52 110 -62 170 -48 232C-84 262 -112 300 -126 358C-92 338 -58 340 -34 360C-6 338 30 338 60 360L90 330ZM270 238C314 200 358 130 384 30C406 110 416 170 402 232C438 262 466 300 480 358C446 338 412 340 388 360C360 338 324 338 294 360L264 330Z','M182 110L226 124L222 142L190 134ZM262 110L240 124L244 142L266 132ZM192 172H216L205 212ZM234 172H258L246 212Z'),
'Witch':('M-20 62C60 30 290 26 380 58C400 66 396 84 372 86C270 96 90 98 -12 90C-36 88 -40 70 -20 62ZM75 60C100 -20 120 -90 215 -150C205 -120 225 -100 250 -96C225 -82 215 -70 220 -40L272 58ZM250 262L420 108L436 124L268 280ZM410 128L470 60L500 92L436 150Z','M182 118L226 128L222 146L190 140ZM262 118L240 128L244 146L266 138ZM92 34H262L268 54H86Z'),
'Jester':('M80 100C30 20 -20 -10 -80 40C-60 -60 60 -80 130 10C130 -70 170 -130 250 -140C220 -100 230 -40 230 10C290 -80 400 -60 430 40C370 -10 320 20 275 100ZM-80 18A24 24 0 1 1 -80 66A24 24 0 1 1 -80 18ZM252 -166A24 24 0 1 1 252 -118A24 24 0 1 1 252 -166ZM430 20A24 24 0 1 1 430 68A24 24 0 1 1 430 20Z','M170 120L192 100L214 120L192 140ZM230 120L248 102L266 120L248 138ZM160 168C180 214 242 214 264 168C242 188 184 188 160 168Z'),
'Sheriff':('M-40 70C0 30 70 62 90 48C96 -20 110 -50 140 -52C160 -54 170 -40 182 -40C196 -40 206 -54 226 -50C254 -46 264 -16 272 46C296 60 360 28 402 66C360 104 280 92 180 92C80 92 0 106 -40 70ZM278 220H400V204H420V246H350L338 290H310L318 246H278Z','M150 176L164 206L196 210L172 232L178 264L150 248L122 264L128 232L104 210L136 206Z'),
'Arsonist':('M60 150C20 90 60 50 50 0C90 20 95 50 100 60C100 0 120 -60 170 -140C180 -80 215 -60 215 -10C235 -30 240 -50 238 -80C290 -20 270 20 290 50C310 40 312 20 310 0C350 60 320 110 285 160ZM262 218L372 178L380 200L268 246ZM372 188C350 150 380 130 384 96C410 126 420 160 396 192Z','M182 122L226 112L222 132L190 142ZM264 122L240 112L244 132L266 142ZM150 250C140 220 170 206 170 176C200 200 214 226 196 254C190 268 160 268 150 250Z')}
SH['Mayor']=('M92 60V-108C92 -124 104 -130 180 -130C256 -130 268 -124 268 -108V60H342C358 60 358 88 342 88H20C4 88 4 60 20 60ZM268 214L330 176L342 196L268 246ZM318 196V-20H338V340H318ZM328 -44A24 24 0 1 1 328 4A24 24 0 1 1 328 -44Z','M92 18H268V44H92ZM182 118L226 122L224 142L186 140ZM262 118L240 122L242 142L264 140ZM96 176L114 168L262 274V300Z')
SH['Doctor']=('M130 60H280V84H130ZM256 72m-46 0a46 46 0 1 1 92 0a46 46 0 1 1 -92 0ZM262 220H322V196H424V292H322V246H262ZM350 196V178C350 164 396 164 396 178V196H384V184H362V196Z','M256 72m-20 0a20 20 0 1 1 40 0a20 20 0 1 1 -40 0ZM182 126H226V142H182ZM240 126H266V142H240ZM364 224H382V236H394V254H382V266H364V254H352V236H364ZM136 184H166V210H192V240H166V266H136V240H110V210H136Z')
# identifiant, couleur claire, couleur sombre, décor, force de la lumière
ROLES = [
    ("Vampire", "#ff5a50", "#a3161c", "v", 1),
    ("Witch", "#ff6a5e", "#c9281f", "s", 1),
    ("Jester", "#ffd257", "#8a3fd1", "j", 0.72),
    ("Sheriff", "#7db8ff", "#2a63c4", "s", 1),
    ("Arsonist", "#ffb347", "#d9480f", "a", 0.8),
    ("Mayor", "#7db8ff", "#2a63c4", "s", 1),
    ("Doctor", "#7db8ff", "#2a63c4", "s", 1),
]
NOMS = {'Vampire': 'Vampire', 'Witch': 'Sorcière', 'Jester': 'Bouffon', 'Sheriff': 'Shérif', 'Arsonist': 'Pyromane', 'Mayor': 'Maire', 'Doctor': 'Docteur'}
panels=''.join(f'<path d="M{x} 0V900" stroke="#04100e" stroke-opacity="0.550" stroke-width="6"></path><path d="M{x+5} 0V900" stroke="#8fd0c0" stroke-opacity="0.080" stroke-width="3"></path>' for x in (900,1380,1840))+'<path d="M900 470H1920" stroke="#04100e" stroke-opacity="0.550" stroke-width="6"></path><path d="M900 475H1920" stroke="#8fd0c0" stroke-opacity="0.080" stroke-width="3"></path>'+''.join(f'<circle cx="{x+dx}" cy="{y}" r="6" fill="#04100e" fill-opacity="0.500"></circle>' for x in (900,1380,1840) for dx in (-26,30) for y in (444,502,868))

random.seed(11)
# --- Vampire : château
bricks=''.join(f'<rect x="{x}" y="{y}" width="{w-8}" height="82" rx="5" fill="#{c}"></rect>' for y,row in [(yy,j) for j,yy in enumerate(range(0,900,90))] for x,w,c in [((i*176)-(88 if row%2 else 0),176,random.choice(['302a38','2b2632','352e3d','28232f'])) for i in range(12)])
def bat(x,y,k): return f'<path transform="translate({x} {y}) scale({k})" d="M0 0C-8 -10 -20 -14 -34 -10C-30 -4 -30 2 -32 8C-24 4 -18 6 -14 12C-8 8 -4 10 0 16C4 10 8 8 14 12C18 6 24 4 32 8C30 2 30 -4 34 -10C20 -14 8 -10 0 0Z" fill="#100c16"></path>'
WIN='M690 560V250C690 170 740 120 790 84C840 120 890 170 890 250V560Z'
castle=f'<rect width="1920" height="900" fill="#17131c"></rect>{bricks}'
window=f'<path d="{WIN}" fill="#141a33" stroke="#0d0a11" stroke-width="22" stroke-linejoin="round"></path><circle cx="796" cy="270" r="72" fill="#f3e9c8"></circle><circle cx="776" cy="252" r="13" fill="#d9cda6"></circle><circle cx="820" cy="292" r="18" fill="#d9cda6"></circle><circle cx="804" cy="236" r="7" fill="#d9cda6"></circle>{bat(748,372,1.1)}{bat(842,424,0.8)}{bat(850,196,0.6)}<path d="M790 90V560M690 340H890M690 470H890" stroke="#0d0a11" stroke-width="11"></path><path d="M664 572H916V604H664Z" fill="#3d3547"></path>'
castlef='<rect y="900" width="1920" height="180" fill="#1b1620"></rect>'+''.join(f'<path d="M{960+(x-960)*0.8} 900L{x*1.35-336} 1080" stroke="#0d0a11" stroke-width="5"></path>' for x in range(0,1921,240))+'<path d="M0 972H1920" stroke="#0d0a11" stroke-width="5"></path>'
# --- Jester : chapiteau
fan=''.join(f'<path d="M1440 -260L{1440+math.tan(a)*1160:.0f} 900L{1440+math.tan(a+0.1)*1160:.0f} 900Z" fill="{"#5b2a9a" if i%2 else "#d9b23a"}" fill-opacity="{1 if i%2 else 0.55}"></path>' for i,a in enumerate([-1.2+0.1*j for j in range(24)]))
def flags(x0,x1,y,sag,n):
    P=[(x0+(x1-x0)*t/n, y+sag*4*(t/n)*(1-t/n)) for t in range(n+1)]
    o=f'<path d="M{x0} {y}Q{(x0+x1)/2} {y+2*sag} {x1} {y}" fill="none" stroke="#160a26" stroke-width="5"></path>'
    for i in range(n):
        (a,b),(c,d)=P[i],P[i+1]; o+=f'<path d="M{a+6:.0f} {b:.0f}L{c-6:.0f} {d:.0f}L{(a+c)/2:.0f} {(b+d)/2+52:.0f}Z" fill="{["#ff6a5e","#ffd257","#7db8ff"][i%3]}"></path>'
    return o
tent=f'<rect width="1920" height="900" fill="#2c1356"></rect>{fan}{flags(620,1240,120,60,9)}{flags(1240,1960,120,60,10)}'
tentf='<rect y="900" width="1920" height="180" fill="#3a1c1a"></rect><ellipse cx="1560" cy="1130" rx="760" ry="222" fill="#8f4a2a"></ellipse><path d="M800 1130A760 222 0 0 1 2320 1130" fill="none" stroke="#ffd257" stroke-width="12"></path>'
# --- Arsonist : incendie
def fire(x0,x1,h,c,sd,op=1):
    random.seed(sd); x=x0; d=f'M{x0} 910'
    while x<x1:
        w=random.randint(54,96); k=h*random.uniform(0.55,1.1); q=random.uniform(-14,18)
        d+=f'C{x+w*.05:.0f} {910-k*.45:.0f} {x+w*.45+q:.0f} {910-k*.55:.0f} {x+w*.42+q:.0f} {910-k:.0f}C{x+w*.75:.0f} {910-k*.6:.0f} {x+w*1.02:.0f} {910-k*.4:.0f} {x+w:.0f} 890'; x+=w
    return f'<path d="{d}V910Z" fill="{c}" fill-opacity="{op}"></path>'
random.seed(3)
emb=''.join(f'<circle cx="{random.randint(760,1900)}" cy="{random.randint(120,820)}" r="{random.choice([3,4,6])}" fill="#ffd27a" fill-opacity="{random.choice([0.5,0.8,1])}"></circle>' for _ in range(46))
burn=f'<rect width="1920" height="900" fill="#3a1a12"></rect>{panels}<path d="M900 0L1010 0L960 120L1040 210L930 300L900 260ZM1920 220L1800 300L1850 420L1760 520L1840 640L1920 660Z" fill="#120806"></path>{fire(520,2000,330,"#8f2408",5,0.9)}'
burnf='<rect y="900" width="1920" height="180" fill="#1d0d09"></rect><path d="M560 1080C700 1010 900 1040 1010 1012C1240 980 1500 960 1920 936V1080Z" fill="#d9480f" fill-opacity="0.350"></path>'
burnfront=fire(1130,2000,120,"#e8590c",8)+fire(1150,2000,74,"#ffc23d",9)+fire(620,960,150,"#e8590c",12)+fire(640,950,86,"#ffc23d",13)+emb


def scene(name, c, k, decor, p):
    def LY(key, x):
        return x if key == decor else ""

    return f'''<svg aria-hidden="true" viewBox="0 0 1920 1080" width="1920" height="1080" style="position: absolute; left: 0; top: 0; display: block"><defs>
<radialGradient id="pool" cx="1470" cy="560" r="640" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="{c}" stop-opacity="0.950"></stop><stop offset="0.620" stop-color="{k}" stop-opacity="0.820"></stop><stop offset="1" stop-color="{k}" stop-opacity="0"></stop></radialGradient>
<linearGradient id="dark" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#050a0a" stop-opacity="0.900"></stop><stop offset="0.360" stop-color="#050a0a" stop-opacity="0.640"></stop><stop offset="0.620" stop-color="#050a0a" stop-opacity="0.120"></stop><stop offset="1" stop-color="#050a0a" stop-opacity="0.050"></stop></linearGradient>
<linearGradient id="fl" x1="0" y1="900" x2="0" y2="1080" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="#15302c"></stop><stop offset="1" stop-color="#0a1816"></stop></linearGradient>
<linearGradient id="cast" x1="1160" y1="1000" x2="1450" y2="900" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="#050b0a" stop-opacity="0.850"></stop><stop offset="1" stop-color="#050b0a" stop-opacity="0.950"></stop></linearGradient></defs>
<rect width="1920" height="1080" fill="#0c1d1a"></rect>{LY("s", wall)}{LY("v",castle)}{LY("j",tent)}{LY("a",burn)}
<rect width="1920" height="900" fill="url(#pool)" fill-opacity="{p}"></rect><rect width="1920" height="900" fill="url(#dark)"></rect>{LY("v",window)}
<g transform="translate(1216 366) scale(1.490)" fill="#07100f"><path d="{PACK}"></path><path d="{BODY}"></path><path d="{SH[name][0]}"></path><path d="{SH[name][1]}" fill="{c}"></path></g>
{LY("s", floor)}{LY("v",castlef)}{LY("j",tentf)}{LY("a",burnf)}<rect y="900" width="1920" height="180" fill="url(#dark)"></rect><path d="M0 900H1920" stroke="#04100e" stroke-width="8"></path>
<path d="M830 1080L1180 900H1810L1920 960V1080Z" fill="{k}" fill-opacity="0.420"></path>
<path d="M985 1010L1262 902H1660L1190 1018Z" fill="url(#cast)"></path>{LY("a",burnfront)}
<g transform="translate(925 690) scale(0.880)">{bean('#c51111','#7a0838')}</g></svg>'''


wall = f'<rect width="1920" height="900" fill="#27514a"></rect>{panels}'
floor = '<rect y="900" width="1920" height="180" fill="url(#fl)"></rect>'

# nom de fichier, texte, taille en pixels sur un écran de 1920 x 1080
TEXTES = [
    ("title", "Even More Roles", 92), ("play", "Jouer", 190), ("inventory", "Inventaire", 96),
    ("shop", "Boutique", 96), ("create", "Créer une partie", 116), ("join", "Rejoindre avec un code", 78),
    ("local", "Partie locale", 84), ("modes", "Autres modes", 84), ("back", "Retour", 56),
    ("news", "Infos", 42), ("account", "Mon compte", 42), ("settings", "Réglages", 42),
    ("credits", "Crédits", 42), ("quit", "Quitter", 42),
] + [("name-" + r[0].lower(), NOMS[r[0]], 72) for r in ROLES]

os.makedirs(SORTIE, exist_ok=True)
json.dump({"scenes": {r[0].lower(): scene(*r) for r in ROLES}, "textes": TEXTES},
          open(os.path.join(SORTIE, "pages.json"), "w", encoding="utf-8"), ensure_ascii=False)
