from PIL import Image, ImageDraw, ImageFont, ImageFilter
import sys
SP=sys.argv[1]; FONT="D:/Unity/SRPG/SRPG/Assets/TextMesh Pro/Fonts/IMFellEnglishSC-Regular.ttf"
GOLD=(214,178,110,255)
def card(name, big, small, pos='low'):
    W,H=1920,1080; im=Image.new('RGBA',(W,H),(0,0,0,0)); d=ImageDraw.Draw(im)
    fb=ImageFont.truetype(FONT,96); fs=ImageFont.truetype(FONT,44)
    y=820 if pos=='low' else 470
    # soft dark band behind
    band=Image.new('RGBA',(W,H),(0,0,0,0)); bd=ImageDraw.Draw(band); bd.rectangle([0,y-40,W,y+(150 if small else 110)],fill=(0,0,0,120)); band=band.filter(ImageFilter.GaussianBlur(30)); im=Image.alpha_composite(im,band); d=ImageDraw.Draw(im)
    def ctext(t,f,yy,c):
        w=d.textlength(t,font=f); 
        sh=Image.new('RGBA',(W,H),(0,0,0,0)); ImageDraw.Draw(sh).text(((W-w)/2+3,yy+3),t,font=f,fill=(0,0,0,200)); sh=sh.filter(ImageFilter.GaussianBlur(4))
        nonlocal_im[0]=Image.alpha_composite(nonlocal_im[0],sh); ImageDraw.Draw(nonlocal_im[0]).text(((W-w)/2,yy),t,font=f,fill=c)
    nonlocal_im=[im]
    ctext(big,fb,y,GOLD)
    if small: ctext(small,fs,y+110,(235,228,215,255))
    nonlocal_im[0].save(f"{SP}/titles/{name}.png")
T={'en':{'t1':("KIRKESTRAND","A city of workers, smoke and iron"),'t2':("THE INDUSTRIAL DISTRICT","Where the city never sleeps"),'t3':("PREPARE","Trade, plan and choose your next mission"),'t4':("FIGHT","Tactical battles on the grid"),'end':"PLAYABLE DEMO"},
   'pt':{'t1':("KIRKESTRAND","Uma cidade de operários, fumaça e ferro"),'t2':("O DISTRITO INDUSTRIAL","Onde a cidade nunca dorme"),'t3':("PREPARE-SE","Negocie, planeje e escolha a próxima missão"),'t4':("LUTE","Batalhas táticas no grid"),'end':"DEMO JOGÁVEL"}}
for lang,t in T.items():
    for k in ['t1','t2','t3','t4']: card(f"{lang}_{k}",*t[k])
    # end card: logo on black + line
    W,H=1920,1080; im=Image.new('RGBA',(W,H),(0,0,0,255)); logo=Image.open("D:/Unity/SRPG/SRPG/Assets/Art/Logo/Logo.png"); logo.thumbnail((1300,720)); im.alpha_composite(logo,((W-logo.width)//2,120))
    d=ImageDraw.Draw(im); f=ImageFont.truetype(FONT,60); w=d.textlength(t['end'],font=f); d.text(((W-w)/2,880),t['end'],font=f,fill=GOLD)
    im.convert('RGB').save(f"{SP}/titles/{lang}_end.png")
print("ok")
