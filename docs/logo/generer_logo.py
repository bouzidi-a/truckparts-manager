"""Logo de TruckParts Manager : un camion blanc sur une tuile bleue, une roue dentée ambre (les pièces).

Produit src/TruckParts.App/Images/logo.png (512 px, pour l'écran) et app.ico (16 à 256 px, pour Windows).
Usage : python docs/logo/generer_logo.py   (Pillow requis : pip install pillow)
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter

ICI = os.path.dirname(os.path.abspath(__file__))
SORTIE = os.path.normpath(os.path.join(ICI, '..', '..', 'src', 'TruckParts.App', 'Images'))
T = 1024  # dessin en grand, réduit ensuite (bords lisses)

BLEU_HAUT = (61, 114, 247)
BLEU_BAS = (24, 58, 178)
BLANC = (255, 255, 255)
AMBRE = (247, 182, 52)


def degrade(taille, haut, bas):
    image = Image.new('RGB', (taille, taille))
    px = image.load()
    for y in range(taille):
        for x in range(taille):
            t = min(1.0, (0.65 * y + 0.35 * x) / taille)
            px[x, y] = tuple(round(haut[i] + (bas[i] - haut[i]) * t) for i in range(3))
    return image


def roue_dentee(d, cx, cy, r_ext, r_int, dents, couleur, trou, couleur_trou):
    points = []
    for i in range(dents * 2):
        angle = math.pi * i / dents
        demi = math.pi / dents * 0.55
        r = r_ext if i % 2 == 0 else r_int
        for a in (angle - demi / 2, angle + demi / 2):
            points.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    d.polygon(points, fill=couleur)
    d.ellipse((cx - r_int * 0.98, cy - r_int * 0.98, cx + r_int * 0.98, cy + r_int * 0.98), fill=couleur)
    d.ellipse((cx - trou, cy - trou, cx + trou, cy + trou), fill=couleur_trou)


def dessiner():
    fond = degrade(T, BLEU_HAUT, BLEU_BAS)
    masque = Image.new('L', (T, T), 0)
    ImageDraw.Draw(masque).rounded_rectangle((0, 0, T - 1, T - 1), radius=230, fill=255)
    logo = Image.new('RGBA', (T, T), (0, 0, 0, 0))
    logo.paste(fond, (0, 0), masque)

    # Reflet léger en haut de la tuile
    reflet = Image.new('L', (T, T), 0)
    ImageDraw.Draw(reflet).ellipse((-300, -700, T + 300, 420), fill=38)
    reflet = Image.composite(reflet, Image.new('L', (T, T), 0), masque)
    logo = Image.composite(Image.new('RGBA', (T, T), (255, 255, 255, 255)), logo, reflet.point(lambda v: v))
    logo.putalpha(masque)

    d = ImageDraw.Draw(logo)
    bleu_trou = (36, 78, 205, 255)
    # Remorque (caisse) et cabine, tournées vers la droite
    d.rounded_rectangle((150, 330, 590, 650), radius=46, fill=BLANC)
    d.polygon([(615, 420), (765, 420), (880, 545), (880, 650), (615, 650)], fill=BLANC)
    d.rounded_rectangle((615, 400, 790, 470), radius=30, fill=BLANC)
    d.polygon([(655, 455), (752, 455), (822, 535), (655, 535)], fill=bleu_trou)  # vitre
    d.rectangle((150, 640, 880, 690), fill=BLANC)  # châssis
    # Roue dentée ambre sur la remorque : les pièces
    roue_dentee(d, 370, 490, 118, 92, 10, AMBRE, 40, BLANC)
    # Roues
    for cx in (280, 470, 770):
        d.ellipse((cx - 82, 700 - 82, cx + 82, 700 + 82), fill=bleu_trou)
        d.ellipse((cx - 66, 700 - 66, cx + 66, 700 + 66), fill=BLANC)
        d.ellipse((cx - 26, 700 - 26, cx + 26, 700 + 26), fill=bleu_trou)
    return logo


def main():
    os.makedirs(SORTIE, exist_ok=True)
    grand = dessiner()
    grand.resize((512, 512), Image.Resampling.LANCZOS).save(os.path.join(SORTIE, 'logo.png'))
    tailles = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
    images = []
    for t in tailles:
        img = grand.resize((t, t), Image.Resampling.LANCZOS)
        if t <= 32:
            img = img.filter(ImageFilter.UnsharpMask(radius=0.6, percent=80, threshold=1))
        images.append(img)
    images[-1].save(os.path.join(SORTIE, 'app.ico'), format='ICO', sizes=[(t, t) for t in tailles], append_images=images[:-1])
    print(os.path.join(SORTIE, 'logo.png'))
    print(os.path.join(SORTIE, 'app.ico'))


if __name__ == '__main__':
    main()
