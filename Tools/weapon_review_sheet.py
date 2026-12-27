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
    ('magias_aaa/magia_1_brasa_1.png', 'Espada de Brasa (zoom normal) · arco de fogo, explosão e dano contido'),
    ('magias_aaa/magia_2_tempestade_2.png', 'Tempestade Arcana (zoom normal) · 8 mísseis teleguiados'),
    ('magias_aaa/magia_3_solo_2.png', 'Solo Sagrado (zoom normal) · cura, área e números contidos'),
    ('arsenal_aaa/arsenal_golpe_2.png', 'Impacto de combate (zoom normal) · martelo e onda de choque'),
]
sheet = Image.new('RGB', (1920, 1200), '#211a2a')
d = ImageDraw.Draw(sheet)
for i, (path, label) in enumerate(panels):
    x, y = i%2*960, i//2*600
    sheet.paste(Image.open(root / path).resize((960, 540), Image.Resampling.LANCZOS), (x, y))
    d.text((x+18, y+552), label, font=bold(23), fill='#f1d57c')
sheet.save(root / 'magias_impacto_zoom_normal.png')

# Comparativo direto ANTES x DEPOIS (zoom normal de jogo) dos golpes à distância e leves.
focus = [
    ('Arco (Flecha)', 'arsenal/arsenal_golpe_6.png', 'arsenal_aaa/arsenal_golpe_6.png', 'Ponta luminosa, rastro triplo, vento no disparo e impacto perfurante'),
    ('Varinha', 'arsenal/arsenal_golpe_8.png', 'arsenal_aaa/arsenal_golpe_8.png', 'Clarão mágico no disparo, rastro arcano com borda escura e estouro'),
    ('Cajado', 'arsenal/arsenal_golpe_7.png', 'arsenal_aaa/arsenal_golpe_7.png', 'Orbe rúnico em 5 camadas + explosão de cratera com runas e colunas'),
    ('Adagas', 'arsenal/arsenal_golpe_3.png', 'arsenal_aaa/arsenal_golpe_3.png', 'Corte duplo cruzado em X com gêmeo escuro e rastro de passo-sombra'),
    ('Lança', 'arsenal/arsenal_golpe_4.png', 'arsenal_aaa/arsenal_golpe_4.png', 'Estocada perfurante longa com anéis sônicos e números contidos'),
    ('Punhos', 'arsenal/arsenal_golpe_9.png', 'arsenal_aaa/arsenal_golpe_9.png', 'Rajada dupla de chi dourado com ondas de impacto e cura'),
]
comp = Image.new('RGB', (1920, 3560), '#1a1423')
dc = ImageDraw.Draw(comp)
dc.text((28, 16), 'Golpes à distância e leves · ANTES (esq.) vs DEPOIS em zoom normal de jogo (dir.)', font=bold(30), fill='#f1d57c')
for idx, (title, before_rel, after_rel, desc) in enumerate(focus):
    y0 = 76 + idx * 580
    comp.paste(Image.open(root / before_rel).resize((940, 528), Image.Resampling.LANCZOS), (14, y0))
    comp.paste(Image.open(root / after_rel).resize((940, 528), Image.Resampling.LANCZOS), (966, y0))
    dc.rectangle((24, y0 + 12, 178, y0 + 48), fill='#3a1f28')
    dc.text((38, y0 + 16), 'ANTES', font=bold(21), fill='#ff9c9c')
    dc.rectangle((976, y0 + 12, 1270, y0 + 48), fill='#1d3b2a')
    dc.text((990, y0 + 16), 'DEPOIS · ZOOM NORMAL', font=bold(21), fill='#9cffb8')
    dc.text((24, y0 + 536), f'{title} — {desc}', font=bold(22), fill='#f1d57c')
comp.save(root / 'golpes_antes_depois_zoom_normal.png')

# Grade completa das 10 classes de arma em zoom normal de jogo (ANTES em cima vs DEPOIS embaixo).
arm_names = ['Espada', 'Machado', 'Martelo', 'Adagas', 'Lança', 'Alabarda', 'Arco', 'Cajado', 'Varinha', 'Punhos']
all_sheet = Image.new('RGB', (3200, 1580), '#1a1423')
da = ImageDraw.Draw(all_sheet)
da.text((24, 12), 'ANTES · todos os 10 tipos de arma (resumo anterior, números grandes e projéteis apagados)', font=bold(28), fill='#ff9c9c')
da.text((24, 802), 'DEPOIS · todos os 10 tipos de arma em ZOOM NORMAL DE JOGO (VFX AAA em camadas e dano contido)', font=bold(28), fill='#9cffb8')
for k in range(10):
    col, row = k % 5, k // 5
    xb = col * 640
    yb_before = 56 + row * 368
    yb_after = 846 + row * 368
    all_sheet.paste(Image.open(root / f'arsenal/arsenal_golpe_{k}.png').resize((632, 355), Image.Resampling.LANCZOS), (xb + 4, yb_before))
    all_sheet.paste(Image.open(root / f'arsenal_aaa/arsenal_golpe_{k}.png').resize((632, 355), Image.Resampling.LANCZOS), (xb + 4, yb_after))
    da.rectangle((xb + 12, yb_after + 10, xb + 190, yb_after + 42), fill='#211a2a')
    da.text((xb + 22, yb_after + 13), arm_names[k], font=bold(20), fill='#f1d57c')
all_sheet.save(root / 'resumo_golpes_antes_depois.png')

# Antes x Depois de empunhadura (escudo oculto em armas de 2 mãos) + 3 magias iniciais em zoom normal.
emp = Image.new('RGB', (1920, 1340), '#1a1423')
de = ImageDraw.Draw(emp)
de.text((24, 14), 'Armas 1 mão vs 2 mãos (escudo oculto em 2 mãos) · ANTES vs DEPOIS', font=bold(28), fill='#f1d57c')
hand_cases = [(2, 'Martelo (2 mãos)'), (4, 'Lança (2 mãos)'), (5, 'Alabarda (2 mãos)'), (7, 'Cajado (2 mãos)'), (0, 'Espada (1 mão + escudo)'), (8, 'Varinha (1 mão + escudo)')]
for idx, (k, lbl) in enumerate(hand_cases):
    x = idx * 320
    emp.paste(Image.open(root / f'arsenal/arsenal_mao_{k}.png').resize((312, 260), Image.Resampling.LANCZOS), (x + 4, 62))
    emp.paste(Image.open(root / f'arsenal_aaa/arsenal_mao_{k}.png').resize((312, 260), Image.Resampling.LANCZOS), (x + 4, 356))
    de.text((x + 12, 326), f'ANTES · {lbl}', font=font(17), fill='#ff9c9c')
    de.text((x + 12, 620), f'DEPOIS · {lbl}', font=bold(17), fill='#9cffb8')
de.text((24, 666), '3 Magias Automáticas em ZOOM NORMAL DE JOGO (Espada de Brasa com presença igual às demais + números contidos)', font=bold(26), fill='#f1d57c')
spell_cases = [
    ('magias_aaa/magia_1_brasa_1.png', 'Espada de Brasa · zoom normal'),
    ('magias_aaa/magia_2_tempestade_2.png', 'Tempestade Arcana · zoom normal'),
    ('magias_aaa/magia_3_solo_2.png', 'Solo Sagrado · zoom normal'),
]
for idx, (rel, lbl) in enumerate(spell_cases):
    x = idx * 640
    emp.paste(Image.open(root / rel).resize((632, 355), Image.Resampling.LANCZOS), (x + 4, 712))
    de.text((x + 14, 1076), lbl, font=bold(21), fill='#f1d57c')
# Linha inferior extra: voo dos 3 projéteis (Arco, Cajado e Varinha) em zoom normal.
de.text((24, 1114), 'Detalhe dos projéteis em voo (zoom normal): Arco, Cajado e Varinha', font=bold(22), fill='#c5d4e1')
for idx, (rel, lbl) in enumerate([('arsenal_aaa/arsenal_golpe_6_voo.png', 'Flecha em voo'), ('arsenal_aaa/arsenal_golpe_7_voo.png', 'Orbe do Cajado em voo'), ('arsenal_aaa/arsenal_golpe_8_voo.png', 'Disparo da Varinha em voo')]):
    x = idx * 640
    crop = Image.open(root / rel)
    w, h = crop.size
    sub = crop.crop((int(w*0.24), int(h*0.28), int(w*0.76), int(h*0.66))).resize((632, 175), Image.Resampling.LANCZOS)
    emp.paste(sub, (x + 4, 1150))
emp.save(root / 'armas_magias_antes_depois_zoom_normal.png')
