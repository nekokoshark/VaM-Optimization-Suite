from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import math, re
OUT=Path(__file__).parent
WHITE='#F0FAFF'; BLUE='#1C617A'; DARK='#090C10'; NAVY='#122E40'; KEYS='#334A66'; GREEN='#14AD5C'; ORANGE='#F59E1A'; RED='#E63B3B'; INK='#163344'; MUTED='#526A78'; LIGHT='#F2F7FA'; BORDER='#C9DCE4'
fontpath=r'C:\Windows\Fonts\msyh.ttc'
boldpath=r'C:\Windows\Fonts\msyhbd.ttc'
def font(size,b=False):return ImageFont.truetype(boldpath if b else fontpath,size)
def text(d,xy,s,size=32,fill=INK,b=False,anchor='la'):
    d.text(xy,s,font=font(size,b),fill=fill,anchor=anchor)
def fit(d,xy,s,maxwide,size=32,fill=WHITE,b=False):
    while d.textlength(s,font=font(size,b))>maxwide and size>12:size-=1
    text(d,xy,s,size,fill,b,'mm')
def box(d,r,fill,outline=None,radius=12,w=2):d.rounded_rectangle(r,radius,fill,outline,width=w)
def arrow(d,start,end,color=RED,width=7):
    d.line([start,end],fill=color,width=width)
    theta=math.atan2(end[1]-start[1],end[0]-start[0]); L=25
    d.polygon([end,(end[0]-L*math.cos(theta-.48),end[1]-L*math.sin(theta-.48)),(end[0]-L*math.cos(theta+.48),end[1]-L*math.sin(theta+.48))],fill=color)
def wrap(d,s,width,size):
    f=font(size); lines=[]; row=''
    for c in re.findall(r"[A-Za-z0-9][A-Za-z0-9._-]*|[^\n]|\n",s):
        if c=='\n':
            lines.append(row);row='';continue
        if row and d.textlength(row+c,font=f)>width:lines.append(row.rstrip());row=c.lstrip()
        else:row+=c
    if row:lines.append(row)
    return lines
def body(d,x,y,s,width,size=31,fill=INK,spacing=1.5):
    for line in wrap(d,s,width,size):text(d,(x,y),line,size,fill);y+=int(size*spacing)
    return y
def page(n,title,subtitle,w=1600,h=1120):
    im=Image.new('RGB',(w,h),LIGHT); d=ImageDraw.Draw(im);text(d,(56,45),'VaM  /  \u56fe\u6587\u4f7f\u7528\u6307\u5357  \u00b7  '+n,28,MUTED,True);text(d,(56,95),title,54,INK,True);text(d,(58,175),subtitle,29,MUTED); return im,d
def polar(cx,cy,r,a):a=math.radians(a-90);return cx+r*math.cos(a),cy+r*math.sin(a)
def wedge(d,cx,cy,inner,outer,angle,span,fill):
    a=angle-span/2;b=angle+span/2
    pts=[polar(cx,cy,outer,a+(b-a)*i/50) for i in range(51)]
    pts +=[polar(cx,cy,inner,b-(b-a)*i/50) for i in range(51)]
    d.polygon(pts,fill=fill)
labels=['Embody','\u8131\u8863','\u6307\u5411\u611f\u5e94','\u62cd\u6444','\u4eba\u7269','\u706f\u5149','\u8868\u60c5','\u64ad\u653e','\u753b\u8d28','\u7269\u7406','\u5f85\u673a/\u6062\u590d','\u5934\u53d1']
short=['\u7b2c\u4e00\u4eba\u79f0\u63a5\u7ba1','\u670d\u88c5\u7f16\u8f91','\u72ec\u7acb\u6307\u5411\u5f00\u5173','\u5f55\u5236\u4e0e\u673a\u4f4d','\u4eba\u7269 / \u5bf9\u9f50','LightLinker','\u8868\u60c5\u63a7\u5236','\u52a8\u4f5c\u64ad\u653e','DLSS / SSS','\u7269\u7406\u63d2\u4ef6\u4e0e\u964d\u8f7d','\u6682\u505c / \u6062\u590d','\u6bdb\u53d1\u4f18\u5316\u6a21\u5f0f']
def wheel(d,cx,cy,scale,active=None):
    def r(x):return x*scale
    d.ellipse((cx-r(430),cy-r(430),cx+r(430),cy+r(430)),fill=DARK)
    for j,l in enumerate(labels):
        a=j*30;wedge(d,cx,cy,r(150),r(430),a,28,ORANGE if j==active else BLUE)
        x,y=polar(cx,cy,r(290),a);fit(d,(x,y),l,scale*175,max(15,int(39*scale)),WHITE,True)
    d.ellipse((cx-r(115),cy-r(115),cx+r(115),cy+r(115)),fill=NAVY)
    text(d,(cx,cy-13*scale),'\u56fa\u5b9a',max(15,int(41*scale)),WHITE,True,'mm')
    text(d,(cx,cy+36*scale),'\u9009\u4e2d\u540e\u677e\u5f00\u6273\u673a',max(11,int(20*scale)),WHITE,False,'mm')
im,d=page('01','\u5706\u76d8 \u00b7 12 \u4e2a\u6bcd\u6309\u94ae','\u952e\u76d8\u9690\u85cf\u65f6\uff0c\u957f\u6309\u53f3\u98df\u6307\u6273\u673a\uff080.35 \u79d2\uff09\u6253\u5f00\uff1b\u6307\u5411\u76ee\u6807\u540e\u677e\u5f00\u6267\u884c\u3002')
box(d,(42,230,1020,1058),'#0B151D',radius=26)
wheel(d,521,644,.92)
# red pointer to Hair area and center
text(d,(90,245),'\u6307\u5411\u5c55\u5f00',27,WHITE,True);arrow(d,(98,280),polar(521,644,395,-30));arrow(d,(90,990),(423,716))
text(d,(180,983),'\u4e2d\u5fc3\uff1a\u590d\u5236\u4e3a\u78c1\u8d34',29,WHITE,True)
text(d,(1120,260),'\u6309\u987a\u65f6\u9488\u6392\u5217',32,INK,True)
for j,(l,s) in enumerate(zip(labels,short)):
    y=320+j*57
    box(d,(1060,y-5,1110,y+43),BLUE,radius=9);text(d,(1085,y+19),str(j+1),25,WHITE,True,'mm')
    text(d,(1125,y),l,29,INK,True);text(d,(1388,y+5),s,22,MUTED)
# compact second column with separate labels if widths exceed
# redraw entries in vertical paired layout with larger usable widths
d.rectangle((1042,305,1574,1025),fill=LIGHT)
for j,(l,s) in enumerate(zip(labels,short)):
    y=318+j*57;box(d,(1060,y-5,1110,y+43),BLUE,radius=9);text(d,(1085,y+19),str(j+1),25,WHITE,True,'mm')
    text(d,(1123,y),l,27,INK,True);text(d,(1300,y+4),s,23,MUTED)
im.save(OUT/'radial-overview.png')
# menu reference: exact parent and children, short descriptions
cards=[
('01  Embody','\u7528\u9014\uff1a\u5207\u6362\u5230\u4eba\u7269\u7684\u7b2c\u4e00\u4eba\u79f0\u89c6\u89d2\u3002','\u600e\u4e48\u7528\uff1a\u9762\u5411\u7537\u6027\u89d2\u8272\uff0c\u9009\u62e9 Embody\uff0c\u63d2\u4ef6\u63a5\u7ba1\u5934\u90e8\u89c6\u89d2\uff08Free Look\uff09\u3002\u518d\u6b21\u9009\u62e9\u9000\u51fa\uff0c\u6062\u590d\u8fdb\u5165\u524d\u7684\u4fef\u4ef0\u89d2\u3002\n\u5b50\u6309\u94ae\u300c\u5bfc\u822a\u590d\u4f4d\u300d\uff1a\u5148\u5173\u95ed Embody\uff0c\u518d\u6062\u590d\u5bfc\u822a\u4f4d\u7f6e\uff1b\u89c6\u89d2\u504f\u79fb\u5f02\u5e38\u65f6\u4f7f\u7528\u3002\u9700\u8981\u5b89\u88c5 Embody\u3002'),
('02  \u8131\u8863','\u7528\u9014\uff1a\u4e0d\u5fc5\u627e\u573a\u666f\u91cc\u6bcf\u4ef6\u8863\u670d\u7684\u8bbe\u7f6e\u9875\u3002','\u600e\u4e48\u7528\uff1a\u6253\u5f00\u5f53\u524d\u4eba\u7269\u7684\u670d\u88c5\u7f16\u8f91\uff0c\u9009\u62e9\u60f3\u7a7f\u6234\u6216\u8131\u4e0b\u7684\u8863\u7269\uff1b\u652f\u6301 ACE \u7684 UI Assist \u65f6\u6253\u5f00\u5176\u7f16\u8f91\u5668\uff0c\u5426\u5219\u56de\u9000\u539f\u751f Clothing\u3002\n\u5237\u65b0\uff1a\u91cd\u65b0\u8bfb\u53d6\u8863\u7269\u72b6\u6001\u3002\u64a4\u9500\uff1a\u6062\u590d\u521a\u521a\u66f4\u6539\u7684\u7a7f\u6234\u72b6\u6001\u3002'),
('03  \u6307\u5411\u611f\u5e94','\u7528\u9014\uff1a\u76f4\u63a5\u6307\u5411\u573a\u666f\u76ee\u6807\u663e\u793a\u76f8\u5173\u64cd\u4f5c\uff0c\u4e09\u79cd\u611f\u5e94\u4e92\u65a5\u3002','\u670d\u88c5\uff1a\u5148\u9762\u5411\u5973\u6027\u89d2\u8272\u5f00\u542f\uff0c\u7528\u53f3\u624b\u5c04\u7ebf\u6307\u5411\u8eab\u4f53\u90e8\u4f4d\uff0c\u663e\u793a\u8be5\u90e8\u4f4d\u8863\u7269\u7f29\u7565\u56fe\uff0c\u8f7b\u70b9\u5207\u6362\u7a7f\u6234\uff0c\u62d6\u52a8\u53ef\u540c\u4f18\u5148\u7ea7\u6392\u5e8f\u3002\n\u5934\u53d1\uff1a\u6307\u5411\u67d0\u7247\u53d1\u578b\uff0c\u8c03\u6574\u5377\u66f2\u3001\u53d1\u91cf\u3001\u6a21\u62df\u548c\u78b0\u649e\uff1b\u4f1a\u628a\u7269\u7406\u964d\u8f7d\u8bbe\u4e3a\u5173\u95ed\uff0c\u907f\u514d\u8986\u76d6\u624b\u8c03\uff1b\u7528\u5b8c\u9700\u8981\u65f6\u91cd\u65b0\u9009\u964d\u8f7d\u6863\u3002\n\u63d2\u4ef6\uff1a\u6307\u5411\u4eba\u7269\uff0c\u5217\u51fa\u5176\u63d2\u4ef6\uff0c\u53ef\u542f\u505c\u6216\u6253\u5f00\u8bbe\u7f6e\uff1b\u9009\u62e9\u6bcd\u6309\u94ae\u7edf\u4e00\u5173\u95ed\u4e09\u79cd\u611f\u5e94\u3002'),
('04  \u62cd\u6444','\u7528\u9014\uff1a\u5f55\u5236\u5f53\u524d VR \u753b\u9762\uff0c\u6216\u8005\u5feb\u901f\u4fdd\u5b58\u591a\u4e2a\u62cd\u6444\u89c6\u89d2\u3002','\u5f55\u5236\uff1a\u8fdb\u5165\u8bbe\u7f6e\uff0c\u9009\u62e9\u5355\u773c\u3001\u7f29\u653e/\u5206\u8fa8\u7387\u3001\u7f16\u7801\u5668\u3001\u5e27\u7387\u3001\u7801\u7387\u3001\u7cfb\u7edf\u6df7\u97f3\uff1b\u300c\u5f00\u59cb/\u505c\u6b62\u300d\u968f\u5f55\u5236\u72b6\u6001\u5207\u6362\uff0c\u4fee\u6539\u8bbe\u7f6e\u524d\u5148\u505c\u6b62\u3002\n\u8fd0\u955c\uff1a\u9762\u671d\u76ee\u6807\u4eba\u7269\u5934\u90e8\u6216\u8eab\u4f53\uff0c\u8bb0\u5f55\u5934\u663e\u4f4d\u7f6e\u4e0e\u671d\u5411\uff08\u76f8\u5bf9\u8be5\u9aa8\u9abc\uff09\uff1b\u4e0a\u4e00\u955c/\u4e0b\u4e00\u955c\u5207\u6362\u5df2\u5b58\u673a\u4f4d\uff0c\u5220\u9664\u6700\u8fd1\u53ef\u5b9a\u4f4d\u7684\u673a\u4f4d\u3002'),
('05  \u4eba\u7269','\u7528\u9014\uff1a\u5feb\u901f\u8fdb\u5165\u5f53\u524d\u4eba\u7269\u7684\u6e38\u620f\u63a7\u5236\u9875\u9762\u3002','\u4eba\u7269\u63a7\u5236\uff1a\u9762\u5411\u76ee\u6807\u4eba\u7269\u9009\u62e9\uff0c\u4f1a\u5207\u5230 VaM \u7f16\u8f91\u6a21\u5f0f\u5e76\u9009\u4e2d\u5176\u4e3b\u63a7\u5236\u5668\u3001\u6253\u5f00\u539f\u751f HUD\u3002\n\u7537\u4eba\uff1a\u9650\u5b9a\u7537\u6027\u76ee\u6807\u64cd\u4f5c\u3002\u5bf9\u9f50\uff1a\u8c03\u7528 DiviningRod\uff0c\u4f7f\u7537\u6027\u89d2\u8272\u6309\u63d2\u4ef6\u8bbe\u5b9a\u53c2\u4e0e\u5bf9\u9f50\u3002\u7537\u4eba\u900f\u660e\uff1a\u901a\u8fc7 GoingGoingGone \u9690\u85cf\u6216\u6062\u590d\u7537\u6027\u53ef\u89c1\u6027\uff0c\u7b2c\u4e8c\u6b21\u9009\u62e9\u8fd8\u539f\u3002'),
('06  \u706f\u5149','\u7528\u9014\uff1a\u96c6\u4e2d\u8c03\u6574\u573a\u666f\u5b9e\u65f6\u5149\u6e90\uff0c\u4e0d\u5fc5\u9010\u4e2a\u627e\u706f\u3002','\u9009\u62e9\u540e\u81ea\u52a8\u6253\u5f00 LightLinker \u4f1a\u8bdd\u63d2\u4ef6\uff1b\u8c03\u6574\u573a\u666f\u4e2d\u7684\u706f\u5149\u3002\u300c\u6062\u590d\u573a\u666f\u539f\u59cb\u706f\u5149\u300d\u4f1a\u6062\u590d\u573a\u666f\u4fdd\u5b58\u65f6\u7684\u706f\u5149\u4f4d\u7f6e\u3001\u53c2\u6570\u548c\u6570\u91cf\uff0c\u4e0d\u91cd\u8f7d\u4eba\u7269\u3002\n\u9700\u8981\u53e6\u884c\u5b89\u88c5\u517c\u5bb9 LightLinker\uff1b\u672a\u5b89\u88c5\u65f6\u6ca1\u6709\u8be5\u63d2\u4ef6\u63d0\u4f9b\u7684\u706f\u5149\u7f16\u8f91\u80fd\u529b\u3002'),
('07  \u8868\u60c5','\u7528\u9014\uff1a\u7ed9\u6307\u5b9a\u4eba\u7269\u9009\u62e9\u8868\u60c5\uff0c\u6216\u81ea\u52a8\u968f\u673a\u64ad\u653e\u8868\u60c5\u3002','\u9762\u5411\u60f3\u63a7\u5236\u7684\u4eba\u7269\u6253\u5f00\u8868\u60c5 Dock\uff0c\u652f\u6301\u9009\u62e9\u3001\u64ad\u653e/\u6682\u505c\u3001\u6536\u85cf\u3001\u7ec4\u5408\u8868\u60c5\uff1b\u8fd8\u53ef\u6682\u65f6\u5c4f\u853d\u573a\u666f\u539f\u672c\u7684\u8868\u60c5\uff0c\u518d\u4ea4\u8fd8\u573a\u666f\u63a7\u5236\u3002\nUJVAM \u81ea\u52a8\u8868\u60c5\uff1a\u6bcf\u4e2a\u89d2\u8272\u72ec\u7acb\u4e71\u5e8f\u8f6e\u64ad\uff0c\u4e0d\u91cd\u590d\u62bd\u53d6\uff1b\u518d\u6b21\u9009\u62e9\u505c\u6b62\u3002'),
('08  \u64ad\u653e','\u7528\u9014\uff1a\u63a7\u5236\u573a\u666f\u52a8\u753b\u7684\u64ad\u653e\u6b65\u9aa4\uff0c\u4e0d\u7528\u627e\u539f\u573a\u666f\u83dc\u5355\u3002','\u521d\u59cb\u5316\uff1a\u8bc6\u522b\u5f53\u524d\u573a\u666f\u652f\u6301\u7684\u52a8\u753b\u6d41\u7a0b\u3002\u666e\u901a\u5e8f\u5217\u53ea\u6709\u4e0a\u4e00\u9879/\u4e0b\u4e00\u9879\uff1b\u53cc\u5c42\u6d41\u7a0b\u4e2d level \u662f\u52a8\u4f5c\u7ec4\u6216\u5927\u9636\u6bb5\uff0cpose \u662f\u8be5\u7ec4\u7684\u5c0f\u9636\u6bb5\u3002\n\u4e0a\u4e00 / \u4e0b\u4e00 level \u5207\u6362\u52a8\u4f5c\u7ec4\uff1b\u4e0a\u4e00 / \u4e0b\u4e00 pose \u53ea\u5728\u672c\u7ec4\u5185\u5207\u6362\uff0c\u4e0d\u81ea\u52a8\u8de8\u7ec4\u3002'),
('09  \u753b\u8d28','\u7528\u9014\uff1a\u5728\u6e05\u6670\u5ea6\u3001\u76ae\u80a4\u5149\u7167\u548c GPU \u5f00\u9500\u4e4b\u95f4\u53d6\u820d\u3002','DLSS \u2192 \u8d85\u91c7\u6837\uff1a\u4f4e\u5185\u90e8\u5206\u8fa8\u7387\u91cd\u5efa\u9ad8\u5206\u8fa8\u76ee\u6807\uff1bAI\u6ee4\u955c\uff1a\u72ec\u7acb\u964d\u566a\uff08\u4e0d\u662f\u8865\u5e27\uff09\uff0c\u53ef\u8c03\u5f3a\u5ea6\u3001Local Tone\u3001Local Structure\u3002\nSSS\uff1a\u63a5\u7ba1\u53d7\u652f\u6301\u5973\u6027\u76ae\u80a4\uff0c\u5f00\u542f\u6b21\u8868\u9762\u6563\u5c04\uff0c\u4f7f\u5149\u7167\u66f4\u67d4\u548c\u3002\u518d\u6b21\u9009\u62e9\u6062\u590d\u539f\u6750\u8d28\uff1b\u4e0d\u652f\u6301\u7684\u76ae\u80a4\u4f1a\u62d2\u7edd\u5e76\u8fd8\u539f\u3002'),
('10  \u7269\u7406','\u7528\u9014\uff1a\u914d\u7f6e\u4eba\u7269\u7269\u7406\u63d2\u4ef6\uff0c\u6216\u964d\u4f4e\u91cd\u573a\u666f\u7684\u6a21\u62df\u5f00\u9500\u3002','\u7269\u7406\u63d2\u4ef6\uff1a\u9762\u5bf9\u5973\u6027\u4eba\u7269\uff0c\u4e00\u952e Apply \u5df2\u6709 BetterBends\u3001OrificeDynamics \u7b49\u63d2\u4ef6\uff0c\u4f9d\u8d56\u76f8\u5e94 VAR\u3002\n\u7269\u7406\u964d\u8f7d\uff1a\u5747\u8861\u8f83\u5c11\u964d\u4f4e\u53d1\u91cf\u3001\u7ec6\u8282\u548c\u5e03\u6599\u79ef\u5206\uff1b\u6fc0\u8fdb\u66f4\u660e\u663e\uff0c\u53ef\u80fd\u6539\u53d8\u8fd0\u52a8\u548c\u53d1\u91cf\uff1b\u5173\u95ed\u6062\u590d\u539f\u503c\u3002\n\u5934\u53d1\u78b0\u649e\uff1a\u505c\u6b62/\u5141\u8bb8\u78b0\u649e\u4f18\u5316\uff1b\u9aa8\u9abc\u4ee3\u7406\uff1a\u51cf\u8f7b\u9aa8\u9abc\u76f8\u5173\u8ba1\u7b97\uff1b\u81ea\u9002\u5e94\u5bc6\u5ea6\uff1a\u968f\u8ddd\u79bb\u8c03\u6574\u53d1\u91cf\uff0c\u53ef\u72ec\u7acb\u5173\u95ed\u3002'),
('11  \u5f85\u673a/\u6062\u590d','\u7528\u9014\uff1a\u6682\u65f6\u79bb\u5f00\u6e38\u620f\u4f46\u4e0d\u9000\u51fa\u573a\u666f\uff0c\u51cf\u5c11\u5f85\u673a\u8d44\u6e90\u5f00\u9500\u3002','\u7b2c\u4e00\u6b21\u9009\uff1a\u9ed1\u5c4f\uff0c\u4fdd\u7559\u53ef\u64cd\u4f5c\u7684\u63d2\u4ef6 UI\uff0c\u51bb\u7ed3\u52a8\u753b\u3001\u6682\u505c\u7269\u7406\u53ca\u6bdb\u53d1/\u8863\u7269\u79ef\u5206\u3001\u6682\u505c\u97f3\u9891\u3001\u7981\u9634\u5f71\uff0c\u964d\u4f4e\u5f85\u673a\u6e32\u67d3\u9891\u7387\u3002\n\u518d\u6b21\u9009\u62e9\uff1a\u6309\u8fdb\u5165\u5f85\u673a\u524d\u7684\u72b6\u6001\u6062\u590d\uff0c\u4e0d\u91cd\u65b0\u52a0\u8f7d\u573a\u666f\u3002\u9ed1\u5c4f\u6062\u590d\uff1a\u6e05\u9664\u573a\u666f\u6b8b\u7559\u7684\u6de1\u51fa\u906e\u7f69\uff0c\u4e0d\u662f\u5e38\u89c4\u5f85\u673a\u5524\u9192\u3002'),
('12  \u5934\u53d1','\u7528\u9014\uff1a\u6309\u573a\u666f\u8d1f\u8f7d\u4e0e\u504f\u597d\u7684\u5934\u53d1\u5916\u89c2\u9009\u62e9\u4f18\u5316\u8def\u5f84\u3002','OnePassHair\uff1a\u5c06\u5934\u53d1\u591a\u706f\u5149\u7167\u96c6\u4e2d\u5230\u4e00\u6b21 Pass\uff1bRealistic\u3001\u5706\u6ed1\u53d1\u4e1d\u3001\u9634\u5f71\u91c7\u6837\u53ef\u8c03\u3002\nHairMagic\uff1a\u53e6\u4e00\u79cd\u5149\u7167/\u5934\u53d1\u6e32\u67d3\u65b9\u5f0f\uff0c\u5f53\u524d\u5f00\u653e\u771f\u5b9e\u5149\u7167\u548c\u7a33\u5b9a\u9634\u5f71\u6863\u4f4d\u3002\n\u4e24\u4e2a\u6a21\u5f0f\u4e92\u65a5\uff1b\u518d\u6b21\u9009\u62e9\u5df2\u542f\u7528\u7684\u6a21\u5f0f\u5173\u95ed\uff0c\u5168\u90e8\u5173\u95ed\u540e\u8fd4\u56de\u81ea\u7814 A9\uff08\u9ed8\u8ba4\uff09\u3002'),
]
for i in range(2):
    im,d=page('02.'+str(i+1),'\u5404\u6bcd\u6309\u94ae\u4e0e\u5b50\u529f\u80fd','\u6301\u7eed\u6309\u4f4f\u6273\u673a\u5c55\u5f00\u5b50\u73af\uff1b\u677e\u5f00\u6267\u884c\uff0c\u6307\u7a7a\u9699\u677e\u5f00\u53d6\u6d88\uff1b\u4e2d\u5fc3\u56fa\u5b9a\u2192\u70b9\u51fb\u52a8\u4f5c\u590d\u5236\u78c1\u8d34\u3002',1600,2160)
    for k,(h,l1,l2) in enumerate(cards[i*6:(i+1)*6]):
        x=50+(k%2)*755;y=242+(k//2)*620
        box(d,(x,y,x+730,y+585),'#FFFFFF',BORDER,18)
        box(d,(x+12,y+12,x+718,y+73),BLUE,radius=11)
        text(d,(x+30,y+23),h,36,WHITE,True)
        pos=body(d,x+28,y+92,l1,675,32,INK,1.45)
        body(d,x+28,pos+18,l2,675,29,MUTED,1.45)
    im.save(OUT/('radial-functions-'+str(i+1)+'.png'))
# Hair actual partially expanded, illustration (child index 0 counterclockwise from mother center)
im,d=page('03','\u5934\u53d1 \u00b7 \u4e09\u7ea7\u83dc\u5355','\u4fdd\u6301\u6273\u673a\u6307\u5411\u300c\u5934\u53d1\u300d\u53ca\u5176\u5b50\u6309\u94ae\uff0c\u5c55\u5f00\u7b2c\u4e09\u5c42\uff1b\u4e24\u79cd\u66ff\u4ee3\u6a21\u5f0f\u4e92\u65a5\u3002',1600,1610)
box(d,(40,225,1010,1265),'#0B151D',radius=24)
cx,cy=535,813;sc=.50
wheel(d,cx,cy,sc,11)
# opposite placement according to actual angular order; two child centers straddle parent angle -30
for angle,l in [(-0,'OnePassHair'),(-60,'HairMagic')]:
    wedge(d,cx,cy,437*sc,650*sc,angle,58,ORANGE if l=='OnePassHair' else BLUE)
    fit(d,polar(cx,cy,543.5*sc,angle),l,145,21,WHITE,True)
# three third-ring tiers: actual 42-degree span with counterclockwise progression
for angle,l in [(42,'Realistic'),(0,'\u5706\u6ed1\u53d1\u4e1d'),(-42,'\u9634\u5f71\u91c7\u6837')]:
    wedge(d,cx,cy,657*sc,860*sc,angle,40,BLUE)
    fit(d,polar(cx,cy,758.5*sc,angle),l,130,21,WHITE,True)
arrow(d,(925,347),polar(cx,cy,545*sc,0))
arrow(d,(160,300),polar(cx,cy,758.5*sc,-42))
text(d,(100,263),'\u7b2c3\u7ea7 \u00b7 \u753b\u8d28\u9009\u9879',30,WHITE,True)
text(d,(625,301),'\u7b2c2\u7ea7 \u00b7 \u6a21\u5f0f',30,WHITE,True)
text(d,(1080,255),'OnePassHair',38,INK,True)
y=body(d,1080,315,'\u70b9\u6a21\u5f0f\u672c\u8eab\u5f00\u542f\u6216\u5173\u95ed\u3002\nRealistic\uff1a\u5207\u6362\u771f\u5b9e\u611f\u5149\u7167\uff1b\u5173\u95ed\u56de Classic\u3002\n\u5706\u6ed1\u53d1\u4e1d\uff1a\u8ba9\u53d1\u4e1d\u5916\u89c2\u66f4\u5706\u6da6\u3002\n\u9634\u5f71\u91c7\u6837\uff1a1\u30014\u30019\u300125\u3001\n50\u3001100 \u5faa\u73af\uff0c\u9ed8\u8ba4 9\uff1b\u6863\u4f4d\u8d8a\u9ad8\u901a\u5e38\u9634\u5f71\u66f4\u7ec6\u817b\uff0c\u5f00\u9500\u4e5f\u53ef\u80fd\u66f4\u5927\u3002',455,30)
text(d,(1080,y+40),'HairMagic',38,INK,True)
y=body(d,1080,y+100,'\u70b9\u51fb\u6a21\u5f0f\u5f00\u542f / \u5173\u95ed\u3002\n\u771f\u5b9e\u5149\u7167\uff1a\u5f53\u524d\u56fa\u5b9a\u3002\n\u7a33\u5b9a\u9634\u5f71\uff1a0\u20134 \u5faa\u73af\uff0c\u8c03\u6574\u9634\u5f71\u8d28\u91cf\u3002\n\u8fd1\u5e73\u6ed1\uff1a\u4e3a\u4fdd\u969c 4\xd7 \u517c\u5bb9\uff0c\u6682\u4e0d\u53ef\u7528\u3002',455,30)
box(d,(1060,y+35,1540,y+220),'#E0F2E9',radius=14)
body(d,1080,y+52,'\u5173\u95ed\u4e24\u4e2a\u6a21\u5f0f \u2192 \u6062\u590d\u81ea\u7814 A9\u3002\n\u9996\u6b21\u5b89\u88c5\u9ed8\u8ba4 A9\u3002',435,29,INK)
im.save(OUT/'radial-hair.png')
# Actual keyboard proportional layout plus callout arrows.
im,d=page('04','VR \u5168\u529f\u80fd\u952e\u76d8','\u84dd\u5e95\u767d\u5b57 \u00b7 \u5b9e\u9645\u5e03\u5c40\u6bd4\u4f8b\uff1b\u7ea2\u8272\u7bad\u5934\u8bf4\u660e\u5e38\u7528\u7684\u7279\u6b8a\u6309\u94ae\u3002',2400,1840)
ox,oy=70,285
box(d,(ox,oy,ox+2260,oy+1106),DARK,radius=22)
def key(x,y,w,h,label,fill=KEYS,size=30):
    x+=ox;y+=oy;box(d,(x,y,x+w,y+h),fill,'#101D29',7,2);fit(d,(x+w/2,y+h/2),label,w-10,size,WHITE)
def row(x,y,keys,base=80,gap=6,h=68):
    for k in keys:
        if isinstance(k,tuple):l,w,*f=k;fill=f[0] if f else KEYS
        else:l,w,fill=k,base,KEYS
        key(x,y,w,h,l,fill);x+=w+gap
quick=['Embody','\u8131\u8863','\u6307\u5411\u611f\u5e94','\u5f55\u5236','\u4eba\u7269','\u706f\u5149','\u8868\u60c5','\u64ad\u653e','DLSS','SSS','\u7269\u7406','\u7269\u7406\u964d\u8f7d','\u8fd0\u955c','\u7537\u4eba','\u5f85\u673a/\u6062\u590d']
bw=(1830-10-10*(len(quick)-1))/len(quick)
for n,l in enumerate(quick):key(10+n*(bw+10),10,bw,58,l,BLUE,27)
key(1840,10,400,58,'\u4e34\u65f6\u5feb\u6377\u952e',BLUE,32)
key(10,80,1480,58,'\u5168\u529f\u80fd\u952e\u76d8  |  \u6807\u9898\u680f\u62d6\u52a8  |  \u5de6\u53f3\u63e1\u628a\u77ed\u6309\uff1a\u5f52\u4f4d',NAVY,30)
key(1500,80,145,58,'\u5f52\u4f4d',BLUE);key(1655,80,175,58,'\u5173\u95ed',BLUE);key(1840,80,195,58,'\u573a\u666f',BLUE)
row(20,150,['Esc']+['F'+str(i) for i in range(1,13)]+[('PrtSc',105),('ScrLk',105),('Pause',105)],101,6,62)
row(20,224,['` ~','1 !','2 @','3 #','4 $','5 %','6 ^','7 &','8 *','9 (','0 )','- _','= +',('Back',142)])
row(1310,224,['Ins','Home','PgUp'],76);row(1562,224,['Num','/','*','-'],61)
row(20,298,[('Tab',108)]+list('QWERTYUIOP')+['[ {','] }',('\\ |',108)])
row(1310,298,['Del','End','PgDn'],76);row(1562,298,['7','8','9','+'],61)
row(20,372,[('Caps',124)]+list('ASDFGHJKL')+['; :',"' \"",('Enter',156)])
row(1562,372,['4','5','6','+'],61)
row(20,446,[('L Shift',148)]+list('ZXCVBNM')+[', <','. >','/ ?',('R Shift',148)])
row(1392,446,['\u2191'],76);row(1562,446,['1','2','3','Enter'],61)
row(20,520,[('Ctrl',112),('Win',112),('Alt',112),('Space',430),('\u8bed\u97f3 RAlt',112,BLUE),('Win',112),('Ctrl',112)])
row(1310,520,['\u2190','\u2193','\u2192'],76);row(1562,520,[('0',128),'.','Enter'],61)
key(1640,606,190,58,'\u4e2d/\u82f1\uff1a\u82f1\u6587',BLUE,27)
# shortcut sidebar
box(d,(ox+1840,oy+150,ox+2240,oy+1080),NAVY,radius=13)
text(d,(ox+2040,oy+239),'\u5f53\u524d\u4e34\u65f6\u5feb\u6377\u952e 1/2',33,WHITE,True,'mm')
gestures=['\u5de6\u98df\u6307\u53cc\u51fb','\u5de6\u63e1\u628a\u53cc\u51fb','\u5de6\u98df\u6307\u4e09\u51fb','\u5de6\u63e1\u628a\u4e09\u51fb','\u53f3\u98df\u6307\u53cc\u51fb','\u53f3\u63e1\u628a\u53cc\u51fb','\u53f3\u98df\u6307\u4e09\u51fb','\u53f3\u63e1\u628a\u4e09\u51fb']
for n,l in enumerate(gestures):
    key(1850,264+n*84,380,76,l+'  \u00b7  \u672a\u7ed1\u5b9a',BLUE,29)
key(1850,944,380,48,'\u4e0b\u4e00\u9875  2/2 >',BLUE,25);key(1850,1022,380,48,'\u9884\u8bbe\u69fd >',BLUE)
# actual helper panel and six facial morphology controls
box(d,(ox+20,oy+606,ox+750,oy+750),NAVY,radius=10)
body(d,ox+42,oy+626,'\u6307\u5411\u952e\u76d8\uff0c\u98df\u6307\u6273\u673a\u6309\u4e0b / \u677e\u5f00\u3002Ctrl\u3001Shift\u3001Alt\u3001Win \u53ef\u4ee5\u9501\u5b9a\uff1b\u5173\u95ed\u65f6\u91ca\u653e\u5168\u90e8\u6309\u952e\u3002',688,29,WHITE)
def slider(x,y,label,value=''):
    box(d,(ox+x,oy+y,ox+x+520,oy+y+120),NAVY,radius=10)
    text(d,(ox+x+20,oy+y+15),label,29,WHITE,True)
    if value:text(d,(ox+x+484,oy+y+15),value,26,WHITE,False,'ra')
    d.line((ox+x+28,oy+y+82,ox+x+492,oy+y+82),fill='#52677D',width=11)
    d.ellipse((ox+x+245,oy+y+68,ox+x+275,oy+y+98),fill=WHITE)
for idx,(l,r) in enumerate([('\u6cd5\u4ee4\u7eb9','\u8c03\u8282\u773c\u7f1d'),('\u8138\u988a\u51f9\u7eb9','\u9f3b\u988a'),('\u5634\u89d2\u4f4e','\u8138\u988a\u5e73\u6ed1')]):
    slider(770,676+idx*140,l)
    slider(1310,676+idx*140,r,'50%' if idx==0 else '')
# red numbered markers point at controls; detailed descriptions remain below canvas.
def mark(x,y,n,tx,ty):
    p=(ox+x,oy+y); q=(ox+tx,oy+ty)
    arrow(d,q,p,width=5)
    d.ellipse((q[0]-22,q[1]-22,q[0]+22,q[1]+22),fill=RED)
    text(d,q,str(n),23,WHITE,True,'mm')
mark(60,553,3,165,595)
mark(870,553,4,825,632)
mark(1720,635,5,1797,665)
mark(1965,110,6,2102,175)
mark(1400,111,7,1440,192)
mark(1030,815,8,806,781)
mark(2050,1046,9,2160,1015)
text(d,(130,227),'\u2460 \u9876\u90e8\u5feb\u6377\u529f\u80fd\u680f\uff1a\u4e0e\u5706\u76d8\u5bf9\u5e94',32,RED,True)
arrow(d,(850,265),(ox+710,oy+41))
text(d,(1280,227),'\u2461 \u4e34\u65f6\u5feb\u6377\u952e\uff1a\u8fdb\u5165\u7ed1\u5b9a\u6a21\u5f0f',32,RED,True)
arrow(d,(1890,265),(ox+2040,oy+40))
notes=['\u2462 Ctrl / Shift / Alt / Win\uff1a\u70b9\u51fb\u9501\u5b9a\uff0c\u518d\u70b9\u91ca\u653e\u3002','\u2463 \u8bed\u97f3 RAlt\uff1a\u6309\u4f4f\u8bf4\u8bdd\uff0c\u677e\u5f00\u7ed3\u675f\uff08\u9700\u914d\u7f6e\u53f3 Alt \u8bed\u97f3\u8f93\u5165\uff09\u3002','\u2464 \u4e2d/\u82f1\uff1a\u5207\u6362\u8f93\u5165\u6a21\u5f0f\u3002','\u2465 \u573a\u666f\uff1a\u91cd\u7f6e\u3001\u4fdd\u5b58\u3001\u4fdd\u5b58\u5f00\u5173\u3002','\u2466 \u6807\u9898\u680f\u62d6\u52a8\uff1b\u5f52\u4f4d / \u5173\u95ed\uff1b\u5de6\u53f3\u63e1\u628a\u77ed\u6309\u5f52\u4f4d\u3002','\u2467 \u9762\u90e8\u6ed1\u6761\uff1a\u76f4\u63a5\u8c03\u8138\u90e8\u5f62\u53d8\u3001\u773c\u7f1d\u7b49\u3002','\u2468 \u9884\u8bbe\u69fd\uff1a\u52a0\u8f7d\u3001\u4fdd\u5b58\u5e76\u5207\u6362\u7ed1\u5b9a\u3002']
for n,t in enumerate(notes):
    x=80+(n%2)*1160;y=1430+(n//2)*78
    body(d,x,y,t,1110,34,INK,1.2)
text(d,(80,1760),'\u53f3\u98df\u6307 + \u63e1\u628a\uff1a\u77ed\u6309\u663e\u793a / \u9690\u85cf\u952e\u76d8\uff0c\u957f\u6309\u6293\u53d6\u79fb\u52a8\uff1b\u5173\u95ed\u952e\u76d8\u81ea\u52a8\u91ca\u653e\u5168\u90e8\u6309\u952e\u3002',32,INK)
im.save(OUT/'keyboard.png')
# Binding steps and preset layout, arrows red
im,d=page('05','\u4e34\u65f6\u5feb\u6377\u952e \u00b7 \u7ed1\u5b9a\u4e0e\u9884\u8bbe','\u7ed1\u5b9a\u4e0d\u662f\u56fa\u5b9a\u7684\u9ed8\u8ba4\u952e\uff1b\u53ef\u9009\u62e9\u5b9e\u4f53\u952e\u3001\u7ec4\u5408\u952e\u6216\u5feb\u6377\u529f\u80fd\u3002',1600,1390)
steps=[('1','\u8fdb\u5165\u7ed1\u5b9a','\u70b9\u51fb\u952e\u76d8\u53f3\u4e0a\u89d2\u300c\u4e34\u65f6\u5feb\u6377\u952e\u300d\u3002'),('2','\u6311\u9009\u76ee\u6807','\u4f9d\u6b21\u70b9\u9009\u4e00\u4e2a\u6216\u591a\u4e2a\u952e\uff08\u4f8b\u5982 Ctrl\u3001S\uff09\uff0c\u4e5f\u53ef\u70b9\u529f\u80fd\u6309\u94ae\u3002\u9009\u4e2d\u952e\u4f1a\u53d8\u6a59\u3002'),('3','\u6267\u884c\u624b\u67c4\u624b\u52bf','\u6267\u884c\u60f3\u7ed1\u5b9a\u7684\u52a8\u4f5c\uff08\u4f8b\u5982\u53f3\u98df\u6307\u53cc\u51fb\uff09\uff0c\u63d0\u793a\u7ed1\u5b9a\u5b8c\u6210\uff1b\u540c\u4e00\u624b\u52bf\u91cd\u65b0\u7ed1\u5b9a\u4f1a\u66ff\u6362\u65e7\u9879\u3002'),('4','\u9000\u51fa\u6216\u7ee7\u7eed','\u53ef\u76f4\u63a5\u7ee7\u7eed\u7ed1\u5b9a\uff0c\u518d\u70b9\u300c\u4e34\u65f6\u5feb\u6377\u952e\u300d\u9000\u51fa\u3002\u53f3\u680f \u00d7 \u5220\u9664\u5bf9\u5e94\u7ed1\u5b9a\u3002')]
for j,(num,h,s) in enumerate(steps):
    y=246+j*220
    box(d,(52,y,1050,y+182),'#FFFFFF',BORDER,18)
    box(d,(72,y+22,155,y+105),BLUE,radius=15);text(d,(114,y+64),num,50,WHITE,True,'mm')
    text(d,(176,y+24),h,36,INK,True);body(d,176,y+83,s,840,29)
    if j<3:arrow(d,(545,y+185),(545,y+216))
box(d,(1090,248,1550,1102),NAVY,radius=18)
text(d,(1320,292),'\u5feb\u6377\u952e\u9884\u8bbe',39,WHITE,True,'mm')
def smallkey(x,y,w,h,l,fill=BLUE):
    box(d,(x,y,x+w,y+h),fill,radius=10);fit(d,(x+w/2,y+h/2),l,w-20,30,WHITE,True)
smallkey(1110,340,420,65,'\u5b58\u5165\u69fd\u4f4d',ORANGE)
for j in range(8):smallkey(1110,420+j*70,420,60,'\u69fd\u4f4d '+str(j+1))
smallkey(1110,994,420,65,'< \u8fd4\u56de\u7ed1\u5b9a\u5217\u8868')
text(d,(55,1168),'16 \u79cd\u624b\u52bf\uff08\u5206\u4e24\u9875\uff09',39,INK,True)
body(d,55,1225,'\u5de6\u53f3\u98df\u6307 / \u63e1\u628a\uff1a\u53cc\u51fb\u3001\u4e09\u51fb\u3002\u53f3 A\u3001\u5de6 X\uff1a\u5355\u51fb\u3001\u53cc\u51fb\u3001\u4e0e\u98df\u6307\u6216\u63e1\u628a\u7ec4\u5408\uff08\u5148\u6309\u4f4f\u6273\u673a\u518d\u6309 A/X\uff09\u3002\u9884\u8bbe\u5171 8 \u69fd\uff1a\u76f4\u63a5\u70b9\u69fd\u52a0\u8f7d\uff1b\u5148\u70b9\u5b58\u5165\u69fd\u4f4d\uff0c\u518d\u70b9\u69fd\u8986\u76d6\u4fdd\u5b58\u3002',1475,31)
im.save(OUT/'bindings.png')
print('generated', [p.name for p in OUT.glob('*.png')])
