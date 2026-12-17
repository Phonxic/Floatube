from pathlib import Path
from PIL import Image, ImageDraw
import json

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'src' / 'Floatube' / 'Assets'
ASSETS.mkdir(parents=True, exist_ok=True)
(ROOT/'checks').mkdir(exist_ok=True)
S = 1024
image = Image.new('RGBA', (S, S))
mask = Image.new('L', (S, S))
ImageDraw.Draw(mask).rounded_rectangle((40, 40, 984, 984), radius=226, fill=255)
gradient = Image.new('RGBA', (S, S))
draw = ImageDraw.Draw(gradient)
for y in range(S):
    t = y / (S-1)
    color = tuple(round(a*(1-t)+b*t) for a,b in zip((42,57,72),(17,21,27)))
    draw.line((0,y,S,y), fill=(*color,255))
image.paste(gradient,(0,0),mask)
draw = ImageDraw.Draw(image)
# Two overlapping windows make the floating-window idea readable at small sizes.
draw.rounded_rectangle((302,188,846,626), radius=78, fill='#244b49', outline='#8fddca', width=34)
draw.rounded_rectangle((157,346,795,810), radius=80, fill='#90deca')
draw.rounded_rectangle((199,388,753,768), radius=43, fill='#152029')
# A centered coral play symbol, deliberately larger than a toolbar glyph.
draw.polygon([(401,452),(401,701),(615,577)], fill='#f17c78')
png = ASSETS/'floatube.png'
ico = ASSETS/'floatube.ico'
image.save(png)
sizes=[(n,n) for n in (16,24,32,48,64,128,256)]
image.save(ico,format='ICO',sizes=sizes)
svg='''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024">
<defs><linearGradient id="tile" x2="0" y2="1"><stop stop-color="#2a3948"/><stop offset="1" stop-color="#11151b"/></linearGradient></defs>
<rect x="40" y="40" width="944" height="944" rx="226" fill="url(#tile)"/>
<rect x="319" y="205" width="510" height="404" rx="61" fill="#244b49" stroke="#8fddca" stroke-width="34"/>
<rect x="157" y="346" width="638" height="464" rx="80" fill="#90deca"/>
<rect x="199" y="388" width="554" height="380" rx="43" fill="#152029"/>
<path d="M401 452V701L615 577Z" fill="#f17c78"/>
</svg>'''
(ASSETS/'floatube.svg').write_text(svg,encoding='utf-8')
opened=Image.open(ico)
actual=sorted(opened.ico.sizes())
assert actual==sizes, (actual,sizes)
assert image.getpixel((0,0))[3]==0
assert image.getbbox()==(40,40,985,985)
# Preview both a desktop-sized and a taskbar-sized rendering without changing the icon.
preview=Image.new('RGB',(600,360),'#e7ebef')
preview.paste(image.resize((256,256),Image.Resampling.LANCZOS),(32,32),image.resize((256,256),Image.Resampling.LANCZOS))
for n,x in [(64,340),(48,440),(32,520)]:
    small=opened.ico.getimage((n,n)).convert('RGBA')
    preview.paste(small,(x,154-n//2),small)
preview.save(ROOT/'checks'/'icon-preview.png')
result={'png':str(png),'ico':str(ico),'ico_sizes':actual,'alpha_corner':image.getpixel((0,0))[3],'status':'passed'}
(ROOT/'checks'/'icon-assets.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result))
