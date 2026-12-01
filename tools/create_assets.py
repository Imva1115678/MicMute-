from PIL import Image, ImageDraw
from pathlib import Path
out=Path(__file__).resolve().parents[1]/'src/MicMute/Assets'
out.mkdir(parents=True,exist_ok=True)
for muted in [False, True]:
 im=Image.new('RGBA',(256,256),(0,0,0,0)); d=ImageDraw.Draw(im)
 d.rounded_rectangle((4,4,252,252),radius=64,fill='#202224')
 c='#ff525f' if muted else '#ffffff'
 d.rounded_rectangle((104,48,152,140),radius=24,outline=c,width=12)
 d.arc((78,78,178,171),0,180,fill=c,width=12)
 d.line((128,172,128,202),fill=c,width=12); d.line((103,202,153,202),fill=c,width=12)
 if muted:
  d.line((65,57,193,192),fill='#202224',width=24); d.line((65,57,193,192),fill=c,width=12)
 else: d.ellipse((192,180,222,210),fill='#45d99a')
 name='MicMuteOff' if muted else 'MicMute'
 im.save(out/(name+'.ico'),sizes=[(16,16),(20,20),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
 im.save(out/(name+'.png'))
print('Created branded multi-resolution icons')
