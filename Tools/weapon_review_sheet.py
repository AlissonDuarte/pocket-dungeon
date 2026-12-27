"""Assemble actual in-game captures, without altering the rendered weapons."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / 'PocketDungeonUnity_capturas'
shots = root / 'armas_corrigidas'
font = lambda size: ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', size)
bold = lambda size: ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf', size)
books = ['Cripta do Aprendiz', 'Pântano Podre', 'Minas Desabando', 'Templo das Areias', 'Fortaleza de Gelo', 'Floresta Assombrada', 'Forja Vulcânica', 'Torre do Cartógrafo']
levels = ['Normal', 'Difícil', 'Pesadelo']
sheet = Image.new('RGB', (2160, 2000), '#211a2a')
d = ImageDraw.Draw(sheet)
d.text((24, 14), 'Armas dos livros · modelos e empunhaduras corrigidos', font=bold(30), fill='#f1d57c')
d.text((24, 56), 'Obtenção: vitória no livro/dificuldade indicada ou recompensa de missão do livro.', font=font(23), fill='white')
for line in (shots / 'armas.tsv').read_text(encoding='utf-8-sig').splitlines():
    idx, book, tier, name, hands = line.split('\t')
    i, b, t = int(idx), int(book)-1, int(tier)
    x, y = i % 6 * 360, 100 + i // 6 * 475
    sheet.paste(Image.open(shots / f'heroi_{i:02}.png'), (x, y))
    for text, offset, f, color in [(name, 362, bold(22), 'white'), (books[b] + ' · ' + levels[t], 397, font(17), '#f1d57c'), (hands, 429, font(19), '#c5d4e1')]:
        w = d.textbbox((0, 0), text, font=f)[2]
        d.text((x+(360-w)/2, y+offset), text, font=f, fill=color)
sheet.save(root / 'armas_corrigidas_grade.png')

panels = [
    ('magias/magia_1_brasa_1_perto.png', 'Espada de Brasa · arco de fogo, explosão e dano contido'),
    ('magias/magia_2_tempestade_2_perto.png', 'Tempestade Arcana · 8 mísseis teleguiados'),
    ('magias/magia_3_solo_2_perto.png', 'Solo Sagrado · cura, área e números limitados de perto'),
    ('arsenal_corrigido/arsenal_golpe_2.png', 'Impacto de combate · martelo e onda de choque'),
]
sheet = Image.new('RGB', (1920, 1200), '#211a2a')
d = ImageDraw.Draw(sheet)
for i, (path, label) in enumerate(panels):
    x, y = i%2*960, i//2*600
    sheet.paste(Image.open(root / path).resize((960, 540), Image.Resampling.LANCZOS), (x, y))
    d.text((x+18, y+552), label, font=bold(24), fill='#f1d57c')
sheet.save(root / 'magias_impacto_revisao.png')

brasa_panels = [
    ('magias/magia_1_brasa_1.png', '1. Câmera do jogo · rastro de fogo no arco + explosão no impacto'),
    ('magias/magia_1_brasa_1_perto.png', '2. De perto · arco em camadas, explosão e "12" sem cobrir o inimigo'),
    ('magias/magia_1_brasa_2_perto.png', '3. Segundo golpe · arco contínuo sobre inimigos já ardendo'),
    ('magias/magia_1_brasa_3_perto.png', '4. Estado queimando · labaredas, coroa de brasa e números contidos'),
]
sheet2 = Image.new('RGB', (1920, 1200), '#211a2a')
d2 = ImageDraw.Draw(sheet2)
for i, (path, label) in enumerate(brasa_panels):
    x, y = i%2*960, i//2*600
    sheet2.paste(Image.open(root / path).resize((960, 540), Image.Resampling.LANCZOS), (x, y))
    d2.text((x+18, y+552), label, font=bold(23), fill='#f1d57c')
sheet2.save(root / 'brasa_dano_revisao.png')
