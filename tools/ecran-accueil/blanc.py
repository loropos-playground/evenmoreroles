"""Met en blanc pur les pixels transparents des textes, sinon leurs bords deviennent gris dans le jeu."""
import glob
import os

from PIL import Image

DOSSIER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../assets/home")
for chemin in glob.glob(os.path.join(DOSSIER, "*.png")):
    if os.path.basename(chemin) in ("previous.png", "next.png"):
        continue
    alpha = Image.open(chemin).convert("RGBA").getchannel("A")
    blanc = Image.new("L", alpha.size, 255)
    Image.merge("RGBA", (blanc, blanc, blanc, alpha)).save(chemin)
