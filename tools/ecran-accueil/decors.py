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
'Arsonist':('M60 150C20 90 60 50 50 0C90 20 95 50 100 60C100 0 120 -60 170 -140C180 -80 215 -60 215 -10C235 -30 240 -50 238 -80C290 -20 270 20 290 50C310 40 312 20 310 0C350 60 320 110 285 160ZM262 218L372 178L380 200L268 246ZM372 188C350 150 380 130 384 96C410 126 420 160 396 192Z','M182 122L226 112L222 132L190 142ZM264 122L240 112L244 132L266 142ZM150 250C140 220 170 206 170 176C200 200 214 226 196 254C190 268 160 268 150 250Z')}
# Tous les contours tournent dans le même sens : là où deux formes se croisent, elles s'additionnent.
SH['Deathtask']=('M52 80C52 -20 100 -62 176 -62C252 -62 300 -20 300 80ZM150 -76H202C210 -76 214 -70 214 -62V-40H138V-62C138 -70 142 -76 150 -76ZM30 72H352C370 72 370 100 352 100H30C12 100 12 72 30 72ZM258 206L352 176L364 210L268 250ZM346 108L446 130L418 260L318 238ZM376 96L420 106L414 132L370 122Z','M182 118L226 128L222 146L190 140ZM262 118L240 128L244 146L266 138ZM126 -34H138V54H122ZM214 -34H226L230 54H214ZM352 144L365 147L362 160L350 157ZM374 149L425 160L422 172L371 161ZM346 174L359 176L356 189L343 186ZM367 178L418 189L416 201L365 190ZM339 203L352 206L349 218L337 216ZM361 208L412 219L409 230L358 219Z')
SH['Journalist']=('M-24 70C40 40 100 52 180 52C260 52 320 40 388 70C350 104 270 98 180 98C90 98 10 104 -24 70ZM72 62C74 -40 104 -76 140 -72C160 -70 168 -58 182 -58C196 -58 206 -72 226 -72C262 -70 286 -40 288 62ZM258 214L340 196L346 238L268 254ZM330 160H350V140H396V160H444C452 160 456 164 456 172V250C456 258 452 262 444 262H330C322 262 318 258 318 250V172C318 164 322 160 330 160Z','M182 120H226V138H182ZM240 120H266V138H240ZM74 32C140 16 220 16 286 32L287 50C220 36 140 36 73 50ZM80 -66L146 -88L151 -72L85 -50ZM88 -42L154 -64L157 -54L91 -32ZM94 -24L142 -40L145 -30L97 -14ZM388 180A32 32 0 1 1 388 244A32 32 0 1 1 388 180ZM428 172H446V184H428Z')
SH['Doctor']=('M130 60H280V84H130ZM256 72m-46 0a46 46 0 1 1 92 0a46 46 0 1 1 -92 0ZM262 220H322V196H424V292H322V246H262ZM350 196V178C350 164 396 164 396 178V196H384V184H362V196Z','M256 72m-20 0a20 20 0 1 1 40 0a20 20 0 1 1 -40 0ZM182 126H226V142H182ZM240 126H266V142H240ZM364 224H382V236H394V254H382V266H364V254H352V236H364ZM136 184H166V210H192V240H166V266H136V240H110V210H136Z')
# identifiant, couleur claire, couleur sombre, décor, force de la lumière
ROLES = [  # rôle, couleur, couleur du halo, décor, force du halo
    ("Vampire", "#ff5a50", "#a3161c", "v", 1),
    ("Witch", "#ff6a5e", "#c9281f", "w", 0.86),
    ("Jester", "#ffd257", "#8a3fd1", "j", 0.72),
    ("Deathtask", "#ff6a5e", "#c9281f", "c", 0.84),
    ("Arsonist", "#ffb347", "#d9480f", "a", 0.8),
    ("Journalist", "#7db8ff", "#2a63c4", "n", 0.86),
    ("Doctor", "#7db8ff", "#2a63c4", "d", 0.8),
]
NOMS = {'Vampire': 'Vampire', 'Witch': 'Sorcière', 'Jester': 'Bouffon', 'Deathtask': 'Contremaître', 'Arsonist': 'Pyromane', 'Journalist': 'Journaliste', 'Doctor': 'Docteur'}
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

# --- Outils communs
O = '#07100f'
def rect(x, y, w, h, c, r=0, o=None, e=8, a=1): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{c}" fill-opacity="{a}"' + (f' stroke="{o}" stroke-width="{e}"' if o else '') + '></rect>'
def disc(x, y, q, c, o=None, e=8, a=1): return f'<circle cx="{x}" cy="{y}" r="{q}" fill="{c}" fill-opacity="{a}"' + (f' stroke="{o}" stroke-width="{e}"' if o else '') + '></circle>'
def path(d, c='none', o=None, e=8, a=1): return f'<path d="{d}" fill="{c}" fill-opacity="{a}"' + (f' stroke="{o}" stroke-width="{e}" stroke-linecap="round" stroke-linejoin="round"' if o else '') + '></path>'
def grp(t, x): return f'<g transform="{t}">{x}</g>'
def glow(x, y, q, c, a): return f'<radialGradient id="g{x}{y}"><stop offset="0" stop-color="{c}" stop-opacity="{a}"></stop><stop offset="1" stop-color="{c}" stop-opacity="0"></stop></radialGradient><circle cx="{x}" cy="{y}" r="{q}" fill="url(#g{x}{y})"></circle>'
def boards(c, l): return f'<rect y="900" width="1920" height="180" fill="{c}"></rect>' + ''.join(path(f'M{960+(x-960)*.8:.0f} 900L{x*1.35-336:.0f} 1080', o=l, e=5) for x in range(0, 1921, 160))
MINI = lambda x, y, k, c, d: grp(f'translate({x} {y}) scale({k})', bean(c, d))

# --- Sorcière : cabane, étagères de potions et chaudron
random.seed(21)
hut = '<rect width="1920" height="900" fill="#22182c"></rect>' + ''.join(rect(x, -10, 112, 920, random.choice(['#33253f', '#2d2138', '#392a46', '#2a1f34'])) + path(f'M{x+random.randint(30,80)} {random.randint(80,300)}V{random.randint(420,820)}', o='#1a1222', e=4) for x in range(0, 1920, 120)) + rect(0, 40, 1920, 46, '#1a1222') + rect(0, 40, 1920, 10, '#4a3858')
def potion(x, y, w, h, c):
    return path(f'M{x-w*.18} {y-h}V{y-h*.62}L{x-w/2} {y-h*.3}V{y-8}Q{x-w/2} {y} {x-w/2+8} {y}H{x+w/2-8}Q{x+w/2} {y} {x+w/2} {y-8}V{y-h*.3}L{x+w*.18} {y-h*.62}V{y-h}Z', '#2c3a40', O, 8) + path(f'M{x-w/2+7} {y-h*.28}H{x+w/2-7}V{y-7}H{x-w/2+7}Z', c) + rect(x - w*.24, y - h - 14, w*.48, 18, '#8a6238', 3, O, 6) + path(f'M{x-w*.28} {y-h*.2}V{y-h*.1}', o='#ffffff', e=5)
def shelf(y, x0, x1): return rect(x0, y, x1 - x0, 20, '#6b4a2b', 3, O, 8) + ''.join(path(f'M{x} {y+20}V{y+56}L{x+36} {y+20}Z', '#4d341d', O, 7) for x in (x0 + 24, x1 - 60))
herbs = ''.join(path(f'M{x} 86V{150+h}', o='#8a6a3a', e=5) + ''.join(path(f'M{x} {140+h}Q{x+a} {170+h} {x+a*1.5:.0f} {230+h}Q{x+a*.3:.0f} {210+h} {x} {140+h}Z', c, O, 5) for a in (-34, -12, 12, 34)) for x, h, c in ((660, 0, '#3f7a3a'), (1120, 10, '#6a4a86')))
hutm = herbs + glow(880, 300, 280, '#58e83f', .25) + shelf(330, 720, 1050) + potion(776, 326, 74, 110, '#58e83f') + potion(866, 326, 60, 82, '#c05bff') + potion(960, 326, 84, 126, '#ff6a5e') + shelf(540, 760, 1080) + potion(1016, 536, 66, 96, '#ffce3d') + path('M800 536V500H920V536Z', '#7a2f4a', O, 7) + path('M812 500V470H908V500Z', '#3b5a86', O, 7) + path('M826 470V446H930V470Z', '#4f7a3f', O, 7)
hutf = boards('#241a1c', '#0d0a11')
cauldron = glow(700, 730, 330, '#58e83f', .5) + path('M590 906L570 940M810 906L830 940', o=O, e=20) + path('M560 740C530 830 580 930 700 930C820 930 870 830 840 740Z', '#262d33', O, 13) + f'<ellipse cx="700" cy="740" rx="156" ry="34" fill="#3b434b" stroke="{O}" stroke-width="13"></ellipse><ellipse cx="700" cy="738" rx="126" ry="21" fill="#58e83f"></ellipse>' + path('M590 790C588 830 602 862 626 880', o='#56636f', e=12) + disc(650, 726, 20, '#9dff7a', O, 7) + disc(738, 716, 28, '#9dff7a', O, 7) + disc(694, 664, 15, '#9dff7a', O, 6) + disc(760, 628, 11, '#9dff7a', O, 5)

# --- Contremaître : chantier, chronomètre et câbles à réparer
site = '<rect width="1920" height="900" fill="#5c4413"></rect>' + ''.join(rect(x, 0, 6, 900, '#3a2a0a') + rect(x + 6, 0, 4, 900, '#8a6a24', a=.5) for x in range(60, 1920, 240)) + ''.join(rect(0, y, 1920, 54, '#8a4a1c', 0, '#1c1206', 8) + ''.join(path(f'M{x} {y+50}L{x+60} {y+4}L{x+120} {y+50}', o='#1c1206', e=8) for x in range(-20, 1920, 120)) for y in (60, 610)) + ''.join(rect(x, 0, 54, 900, '#a3591f', 0, '#1c1206', 8) + ''.join(disc(x + 27, y, 7, '#1c1206') for y in range(40, 900, 90)) for x in (590, 1800))
hazard = rect(0, 820, 1920, 80, '#ffce3d') + ''.join(path(f'M{x} 900L{x+80} 820H{x+140}L{x+60} 900Z', '#17130a') for x in range(-120, 1920, 120)) + path('M0 820H1920', o='#17130a', e=8)
def timer(x, y, q):
    return rect(x - 22, y - q - 52, 44, 40, '#8b98a2', 6, O, 10) + disc(x, y, q, '#8b98a2', O, 12) + disc(x, y, q - 24, '#f7f0dc', O, 6) + path(f'M{x} {y}V{y-q+27}A{q-27} {q-27} 0 1 1 {x-(q-27)*.94:.0f} {y+(q-27)*.34:.0f}Z', '#ff4b42') + ''.join(path(f'M{x+math.sin(t)*(q-46):.0f} {y-math.cos(t)*(q-46):.0f}L{x+math.sin(t)*(q-32):.0f} {y-math.cos(t)*(q-32):.0f}', o=O, e=7) for t in [math.pi * i / 6 for i in range(12)]) + path(f'M{x} {y}L{x-(q-50)*.94:.0f} {y+(q-50)*.34:.0f}', o=O, e=11) + disc(x, y, 12, O)
wires = rect(720, 440, 350, 250, '#8b98a2', 12, O, 12) + rect(746, 466, 298, 198, '#16242b', 6, O, 6) + ''.join(path(f'M746 {490+50*i}C850 {490+50*i} 900 {490+50*j} 960 {490+50*j}', o=O, e=22) + path(f'M746 {490+50*i}C850 {490+50*i} 900 {490+50*j} {e} {490+50*j}', o=c, e=13) for i, j, c, e in ((0, 2, '#ff4b42', 1042), (1, 0, '#ffce3d', 1042), (2, 3, '#4a8bff', 930), (3, 1, '#ed54ba', 1042))) + path('M934 640L962 622M936 646L970 646M932 634L950 606', o='#ffe08a', e=6)
sitem = path('M900 0V96', o='#17130a', e=12) + timer(900, 262, 122) + wires
sitef = '<rect y="900" width="1920" height="180" fill="#2c2412"></rect>' + ''.join(path(f'M{960+(x-960)*.8:.0f} 900L{x*1.35-336:.0f} 1080', o='#120e06', e=5) for x in range(0, 1921, 240)) + path('M0 972H1920', o='#120e06', e=5)
def cone(x, y, k): return grp(f'translate({x} {y}) scale({k})', path('M-34 0L-10 -120H10L34 0Z', '#ff7a2e', O, 9) + path('M-26 -36L-19 -72H19L26 -36Z', '#fff4e0') + rect(-58, -6, 116, 22, '#d95a16', 5, O, 9))
cones = cone(650, 938, 1.1) + cone(792, 924, .85)

# --- Journaliste : salle de rédaction, enquête en cours sur le mur
news = '<rect width="1920" height="900" fill="#1c2c44"></rect>' + ''.join(rect(x, 70, 330, 520, '#0c1626', 6, '#0a111c', 18) for x in (240, 1120, 1520))
random.seed(33)
for x0 in (240, 1120, 1520):
    x = x0 + 10
    while x < x0 + 320:
        w = min(random.randint(46, 84), x0 + 320 - x); h = random.randint(140, 380); news += rect(x, 580 - h, w, h, random.choice(['#1d3352', '#24406a', '#182a45'])) + ''.join(rect(a, b, 9, 13, '#ffd88a', a=.85) for a in range(x + 10, x + w - 12, 20) for b in range(596 - h, 560, 28) if random.random() < .42); x += w
    news += ''.join(rect(x0 + 9, y, 312, 9, '#0a111c') for y in range(110, 580, 42)) + rect(x0 - 24, 590, 378, 26, '#33496b', 4, '#0a111c', 8)
news += rect(0, 760, 1920, 140, '#14213a') + path('M0 760H1920', o='#0a111c', e=10)
def photo(x, y, a, x1): return grp(f'translate({x} {y}) rotate({a})', rect(-62, -66, 124, 148, '#f7f4ea', 4, O, 7) + rect(-48, -52, 96, 94, '#7f97b8', 2) + x1 + path('M-40 62H30', o='#8b98a2', e=7))
FACE = lambda c, d: MINI(-38, -46, .235, c, d)
def pin(x, y): return disc(x, y, 11, '#ff4b42', O, 5)
board = rect(620, 90, 500, 470, '#a87542', 6, '#4d2f16', 22) + ''.join(disc(random.randint(650, 1090), random.randint(120, 530), 4, '#7d5227') for _ in range(40)) + photo(716, 212, -6, FACE('#ed54ba', '#ab2bad')) + photo(1010, 222, 5, FACE('#38fedc', '#24a8be')) + photo(880, 440, 3, FACE('#f5f557', '#c38823')) + grp('translate(716 452) rotate(4)', rect(-66, -56, 132, 118, '#f7f4ea', 3, O, 7) + rect(-50, -40, 100, 20, '#2c3238') + rect(-50, -8, 44, 52, '#8b98a2') + path('M8 -4H48M8 16H48M8 36H36', o='#8b98a2', e=7)) + grp('translate(1032 456) rotate(-5)', rect(-48, -46, 96, 92, '#ffe27a', 2, O, 7) + f'<path d="M-16 -14C-16 -34 18 -34 18 -14C18 2 0 2 0 16" fill="none" stroke="{O}" stroke-width="10" stroke-linecap="round"></path>' + disc(0, 32, 6, O)) + path('M716 146L1010 156L880 372L716 146M880 372L716 398M880 372L1032 412', o='#ff4b42', e=6) + pin(716, 146) + pin(1010, 156) + pin(880, 372) + pin(716, 398) + pin(1032, 412)
newsf = boards('#1c2433', '#0a101a')
def paper(x, y, a, k): return grp(f'translate({x} {y}) rotate({a}) scale({k} {k*.5})', rect(-90, -110, 180, 220, '#e9e4d4', 2, O, 9) + rect(-70, -88, 140, 34, '#2c3238') + rect(-70, -38, 66, 80, '#8b98a2') + path('M14 -32H68M14 -8H68M14 16H68M14 40H68M-70 66H68M-70 86H40', o='#8b98a2', e=8))
papers = paper(690, 926, -8, .6) + paper(838, 958, 8, .8) + paper(766, 930, 22, .55)

# --- Docteur : infirmerie, moniteur et scanner
med = '<rect width="1920" height="900" fill="#1f5a63"></rect>' + ''.join(path(f'M{x} 0V640', o='#123c44', e=4) for x in range(40, 1920, 100)) + ''.join(path(f'M0 {y}H1920', o='#123c44', e=4) for y in range(40, 640, 100)) + rect(0, 640, 1920, 260, '#d3e6e6', a=.22) + rect(0, 630, 1920, 22, '#8fd0d6', 0, '#0d2c32', 7) + ''.join(rect(x, 676, 210, 190, '#2f7480', 10, '#0d2c32', 8) + rect(x + 70, 706, 70, 16, '#0d2c32', 6) for x in (60, 300, 1380, 1640))
ecg = 'M664 300H740L762 262L784 300H806L832 178L864 372L888 300H934L956 274L978 300H1056'
medm = path('M860 0V110', o='#0d2c32', e=22) + glow(860, 270, 400, '#58e8c8', .3) + rect(636, 110, 448, 320, '#c9d9dc', 18, O, 12) + rect(664, 138, 392, 236, '#08211f', 8, O, 8) + ''.join(path(f'M{x} 142V370', o='#14463f', e=3) for x in range(704, 1056, 40)) + ''.join(path(f'M668 {y}H1052', o='#14463f', e=3) for y in range(178, 370, 40)) + path(ecg, o='#2a8f74', e=18) + path(ecg, o='#7dffcf', e=8) + disc(690, 402, 10, '#ff4b42', O, 5) + disc(724, 402, 10, '#ffce3d', O, 5) + rect(960, 392, 90, 20, '#56636f', 6, O, 5)
medf = '<rect y="900" width="1920" height="180" fill="#16414a"></rect>' + ''.join(path(f'M{960+(x-960)*.8:.0f} 900L{x*1.35-336:.0f} 1080', o='#0a262c', e=5) for x in range(0, 1921, 160)) + path('M0 942H1920M0 1000H1920', o='#0a262c', e=5)
ring = lambda y, rx, c, o, e, a=1: f'<ellipse cx="730" cy="{y}" rx="{rx}" ry="{rx*.2:.0f}" fill="{c}" fill-opacity="{a}"' + (f' stroke="{o}" stroke-width="{e}"' if o else '') + '></ellipse>'
scan = ring(962, 176, '#2c3a40', O, 12) + ring(944, 172, '#8fa3a8', O, 10) + ring(940, 128, '#0f3a33', O, 7) + '<path d="M612 940V600H848V940A118 24 0 0 1 612 940Z" fill="#58ffb8" fill-opacity="0.2"></path>' + ring(600, 118, '#58ffb8', '#a8ffe0', 5, .3) + ring(720, 118, 'none', '#a8ffe0', 5) + ring(836, 118, 'none', '#58ffb8', 5) + ring(938, 112, '#58ffb8', None, 0, .55)

# décor : derrière le halo, devant le halo, sol, premier plan
DECORS = {
    "v": (castle, window, castlef, ""), "j": (tent, "", tentf, ""), "a": (burn, "", burnf, burnfront),
    "w": (hut, hutm, hutf, cauldron), "c": (site + hazard, sitem, sitef, cones),
    "n": (news, board, newsf, papers), "d": (med, medm, medf, grp('translate(0 -26)', scan)),
}


def scene(name, c, k, decor, p):
    fond, milieu, sol, devant = DECORS[decor]
    return f'''<svg aria-hidden="true" viewBox="0 0 1920 1080" width="1920" height="1080" style="position: absolute; left: 0; top: 0; display: block"><defs>
<radialGradient id="pool" cx="1470" cy="560" r="640" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="{c}" stop-opacity="0.950"></stop><stop offset="0.620" stop-color="{k}" stop-opacity="0.820"></stop><stop offset="1" stop-color="{k}" stop-opacity="0"></stop></radialGradient>
<linearGradient id="dark" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#050a0a" stop-opacity="0.900"></stop><stop offset="0.360" stop-color="#050a0a" stop-opacity="0.640"></stop><stop offset="0.620" stop-color="#050a0a" stop-opacity="0.120"></stop><stop offset="1" stop-color="#050a0a" stop-opacity="0.050"></stop></linearGradient>
<linearGradient id="cast" x1="1160" y1="1000" x2="1450" y2="900" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="#050b0a" stop-opacity="0.850"></stop><stop offset="1" stop-color="#050b0a" stop-opacity="0.950"></stop></linearGradient></defs>
<rect width="1920" height="1080" fill="#0c1d1a"></rect>{fond}
<rect width="1920" height="900" fill="url(#pool)" fill-opacity="{p}"></rect><rect width="1920" height="900" fill="url(#dark)"></rect>{milieu}
<g transform="translate(1216 366) scale(1.490)" fill="#07100f"><path d="{PACK}"></path><path d="{BODY}"></path><path d="{SH[name][0]}"></path><path d="{SH[name][1]}" fill="{c}"></path></g>
{sol}<rect y="900" width="1920" height="180" fill="url(#dark)"></rect><path d="M0 900H1920" stroke="#04100e" stroke-width="8"></path>
<path d="M830 1080L1180 900H1810L1920 960V1080Z" fill="{k}" fill-opacity="0.420"></path>
<path d="M985 1010L1262 902H1660L1190 1018Z" fill="url(#cast)"></path>{devant}
<g transform="translate(925 690) scale(0.880)">{bean('#c51111','#7a0838')}</g></svg>'''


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
