from PIL import Image, ImageDraw, ImageFont
import math
# Pranchas de proposta das ligações que faltam (rodar: python3 tools/proposta/ligacoes_faltantes.py)
F='/usr/share/fonts/truetype/ibm-plex/'
def font(n,s):
    try: return ImageFont.truetype(F+n,s)
    except: return ImageFont.load_default()
fT=font('IBMPlexSans-SemiBold.ttf',34); fS=font('IBMPlexSans-Regular.ttf',20); fB=font('IBMPlexSans-SemiBold.ttf',20)
fM=font('IBMPlexMono-Regular.ttf',17); fD=font('IBMPlexSans-SemiBold.ttf',22); fN=font('IBMPlexSans-Regular.ttf',17)
AZ=(29,95,176); TX=(15,20,23); MU=(90,101,107); BG=(243,245,244); LN=(213,219,218)
ACO=(214,228,244); ACOL=(29,95,176); CH=(200,204,206); CHL=(70,78,84); PAR=(200,67,46); CONC=(226,220,205)
W,H=1800,1000
class S:
    def __init__(s,num,titulo,sub):
        s.im=Image.new('RGB',(W,H),'white'); s.d=ImageDraw.Draw(s.im)
        s.d.rectangle([0,0,W,92],fill=(10,15,18)); s.d.rectangle([0,92,W,96],fill=AZ)
        s.d.text((32,14),titulo,font=fT,fill='white'); s.d.text((34,58),sub,font=fN,fill=(170,184,190))
        s.d.text((W-250,34),'PROPOSTA · %s'%num,font=fM,fill=(170,184,190))
        s.d.rectangle([1130,96,W,H],fill=BG); s.d.line([1130,96,1130,H],fill=LN,width=2); s.y=120
    def aco(s,x0,y0,x1,y1): s.d.rectangle([x0,y0,x1,y1],fill=ACO,outline=ACOL,width=2)
    def chapa(s,x0,y0,x1,y1): s.d.rectangle([x0,y0,x1,y1],fill=CH,outline=CHL,width=2)
    def poli(s,pts,fill=CH,line=CHL): s.d.polygon(pts,fill=fill,outline=line); s.d.line(pts+[pts[0]],fill=line,width=2)
    def furo(s,x,y,r=7): s.d.ellipse([x-r,y-r,x+r,y+r],fill='white',outline=PAR,width=3)
    def paraf(s,x,y0,y1,w=7): s.d.rectangle([x-w/2,y0,x+w/2,y1],fill=PAR); s.d.rectangle([x-w,y0-6,x+w,y0],fill=PAR); s.d.rectangle([x-w,y1,x+w,y1+6],fill=PAR)
    def parafh(s,y,x0,x1,w=7): s.d.rectangle([x0,y-w/2,x1,y+w/2],fill=PAR); s.d.rectangle([x0-6,y-w,x0,y+w],fill=PAR); s.d.rectangle([x1,y-w,x1+6,y+w],fill=PAR)
    def cota(s,x0,y0,x1,y1,t,off=(0,-28)):
        s.d.line([x0,y0,x1,y1],fill=TX,width=2)
        for (x,y) in ((x0,y0),(x1,y1)): s.d.line([x-6,y+6,x+6,y-6],fill=TX,width=2)
        cx,cy=(x0+x1)/2+off[0],(y0+y1)/2+off[1]; w=s.d.textlength(t,font=fD)
        s.d.ellipse([cx-15,cy-2,cx+15,cy+28],fill='white',outline=AZ,width=2); s.d.text((cx-w/2,cy),t,font=fD,fill=AZ)
    def solda(s,x,y,t='solda'): s.d.polygon([(x,y),(x+12,y),(x,y-12)],fill=TX); s.d.text((x+16,y-20),t,font=fN,fill=MU)
    def nota(s,x,y,t): s.d.text((x,y),t,font=fN,fill=MU)
    def rot(s,x,y,t): s.d.text((x,y),t,font=fB,fill=TX)
    def sec(s,t):
        s.d.text((1160,s.y),t.upper(),font=fM,fill=AZ); s.y+=30
    def item(s,k,t):
        if k: s.d.ellipse([1160,s.y,1190,s.y+28],outline=AZ,width=2); s.d.text((1175-s.d.textlength(k,font=fB)/2,s.y+1),k,font=fB,fill=AZ)
        else: s.d.rectangle([1170,s.y+10,1178,s.y+18],fill=MU)
        x=1202; words=t.split(' '); line=''
        for w in words:
            if s.d.textlength(line+' '+w,font=fS)>W-x-30: s.d.text((x,s.y+1),line,font=fS,fill=TX); s.y+=27; line=w
            else: line=(line+' '+w).strip()
        s.d.text((x,s.y+1),line,font=fS,fill=TX); s.y+=33
    def gap(s,n=14): s.y+=n
    def save(s,n): s.im.save(n); print(n)
def quebra(s,x,y0,y1):
    s.d.line([x,y0-8,x-8,(y0+y1)/2-10,x+8,(y0+y1)/2+10,x,y1+8],fill=ACOL,width=2)

# 1 ─ Emenda com talas (I/H e U)
s=S('1/6','Emenda com talas parafusadas — perfil I/H e U','Duas peças do mesmo perfil alinhadas · talas nas mesas e na alma · comando HN_EMENDA')
y0,y1=330,610; tf=22
for (a,b) in ((90,555),(565,1030)):
    s.aco(a,y0,b,y0+tf); s.aco(a,y1-tf,b,y1); s.aco(a,y0+tf,b,y1-tf)
    s.d.line([a,y0+tf,b,y0+tf],fill=ACOL,width=2); s.d.line([a,y1-tf,b,y1-tf],fill=ACOL,width=2)
quebra(s,90,y0,y1); quebra(s,1030,y0,y1)
s.chapa(340,y0-16,780,y0); s.chapa(340,y1,780,y1+16); s.chapa(400,y0+70,720,y1-70)
for x in (380,450,520,600,670,740): s.paraf(x,y0-16,y0+tf); s.paraf(x,y1-tf,y1+16)
for x in (440,510,610,680):
    for y in (y0+110,y0+140+30,y1-110): s.furo(x,y)
s.cota(555,y0-70,565,y0-70,'1',(0,-36)); s.cota(340,y1+60,780,y1+60,'2',(0,8)); s.cota(400,y1-40,720,y1-40,'4',(0,-30))
s.cota(800,y0-16,800,y0,'3',(34,-14)); s.cota(745,y0+70,745,y1-70,'5',(30,-14))
s.rot(90,y0-120,'Vista lateral'); s.nota(340,800,'Perfil U: mesma solução, com tala de alma de um lado só'); s.nota(340,826,'(lado plano) e talas nas duas mesas.')
# seção
cx=120; yy=720
s.rot(90,690,'Seção'); 
s.aco(cx,yy+20,cx+150,yy+34); s.aco(cx,yy+206,cx+150,yy+220); s.aco(cx+68,yy+34,cx+82,yy+206)
s.chapa(cx,yy+8,cx+150,yy+20); s.chapa(cx,yy+220,cx+150,yy+232); s.chapa(cx+58,yy+70,cx+68,yy+170); s.chapa(cx+82,yy+70,cx+92,yy+170)
for x in (cx+28,cx+122): s.paraf(x,yy+8,yy+34,5); s.paraf(x,yy+206,yy+232,5)
s.parafh(yy+100,cx+58,cx+92,5); s.parafh(yy+140,cx+58,cx+92,5)
s.sec('Campos'); 
for k,t in (('1','Folga entre as pontas (padrão 5 mm)'),('2','Tala de mesa: comprimento, largura (= mesa) e espessura'),('3','Espessura da tala de mesa (≥ mesa do perfil)'),('4','Tala de alma: comprimento, altura e espessura; 1 ou 2 lados'),('5','Altura da tala de alma'),('','Parafuso: diâmetro e classe (da tabela de fixação)'),('','Mesa: nº de filas por lado e gabarito; alma: linhas × colunas'),('','Posição: ponto clicado ao longo da peça ou distância da ponta')): s.item(k,t)
s.gap(); s.sec('Verificações (construtivas)')
for t in ('Distância furo–borda e entre furos (mínimos da NBR 8800, como nas outras ligações)','Tala de alma cabe entre as mesas (com raio/solda)','Espessura das talas ≥ espessura da mesa/alma emendada','Mínimo de 2 parafusos por lado em cada tala','As duas peças têm o mesmo perfil e estão alinhadas'): s.item('',t)
s.gap(); s.sec('Peças geradas'); s.item('','Talas (chapas com furos), parafusos, porcas e arruelas; furos nas duas peças; peça cortada no ponto se for uma só')
s.save('01_emenda_talas_I_U.png')

# 2 ─ Emenda de cantoneira
s=S('2/6','Emenda de cantoneira (L)','Duas cantoneiras alinhadas · chapa em cada aba ou cantoneira cobrejunta · comando HN_EMENDA')
y=420
for (a,b) in ((90,555),(565,1030)): s.aco(a,y,b,y+150); s.d.line([a,y+18,b,y+18],fill=ACOL,width=2)
quebra(s,90,y,y+150); quebra(s,1030,y,y+150)
s.chapa(360,y+34,760,y+140)
for x in (410,490,630,710): s.furo(x,y+88)
s.chapa(360,y-14,760,y)
for x in (410,490,630,710): s.paraf(x,y-14,y+18)
s.cota(555,y-70,565,y-70,'1',(0,-36)); s.cota(360,y+200,760,y+200,'2',(0,8)); s.cota(410,y+235+30,490,y+235+30,'3',(0,8)); s.cota(785,y+34,785,y+140,'4',(30,-14))
s.rot(90,y-130,'Vista lateral'); s.rot(90,740,'Seção')
cx=130; yy=780; s.aco(cx,yy,cx+14,yy+150); s.aco(cx,yy+136,cx+150,yy+150); s.chapa(cx+14,yy+20,cx+24,yy+126); s.chapa(cx+30,yy+126,cx+140,yy+136)
s.parafh(yy+70,cx,cx+24,5); s.paraf(cx+90,yy+126,yy+150,5)
s.nota(330,800,'Variante: cantoneira cobrejunta da mesma bitola por dentro,'); s.nota(330,826,'no lugar das duas chapas.')
s.sec('Campos')
for k,t in (('1','Folga entre as pontas (padrão 5 mm)'),('2','Comprimento da tala'),('3','Passo dos parafusos e distância à borda'),('4','Largura da tala (padrão: aba − raio)'),('','Solução: chapa em cada aba · chapa em uma aba · cantoneira cobrejunta'),('','Espessura da tala (padrão: a da cantoneira)'),('','Parafuso: diâmetro, classe e quantidade por lado (padrão 2)')): s.item(k,t)
s.gap(); s.sec('Verificações (construtivas)')
for t in ('Furo–borda e entre furos (NBR 8800)','Gabarito do furo na aba (porca não bate no raio da cantoneira)','Mínimo de 2 parafusos por lado','Tala não mais fina que a cantoneira'): s.item('',t)
s.gap(); s.sec('Peças geradas'); s.item('','Talas, parafusos, porcas e arruelas; furos nas duas cantoneiras')
s.save('02_emenda_cantoneira.png')

# 3 ─ Emenda de tubo por flange
s=S('3/6','Emenda de tubo com flanges','Tubo quadrado, retangular ou circular · chapa de topo soldada em cada ponta · comando HN_EMENDA')
y=400
s.aco(90,y,540,y+140); s.aco(580,y,1030,y+140); quebra(s,90,y,y+140); quebra(s,1030,y,y+140)
s.chapa(540,y-70,558,y+210); s.chapa(562,y-70,580,y+210)
s.parafh(y-40,540,580); s.parafh(y+180,540,580)
s.solda(528,y,'filete em volta'); 
s.cota(540,y-110,558,y-110,'1',(0,-36)); s.cota(620,y-70,620,y+210,'2',(34,-14)); s.cota(470,y-40,470,y,'3',(-34,-14))
s.rot(90,y-150,'Vista lateral'); s.rot(90,690,'Flange — vista de frente')
cx=100; yy=730
s.chapa(cx,yy,cx+230,yy+230); s.aco(cx+55,yy+55,cx+175,yy+175); s.d.rectangle([cx+63,yy+63,cx+167,yy+167],fill='white',outline=ACOL,width=2)
for dx in (25,205):
    for dy in (25,205): s.furo(cx+dx,yy+dy)
cx=420; s.d.ellipse([cx,yy,cx+230,yy+230],fill=CH,outline=CHL,width=2); s.d.ellipse([cx+55,yy+55,cx+175,yy+175],fill=ACO,outline=ACOL,width=2); s.d.ellipse([cx+63,yy+63,cx+167,yy+167],fill='white',outline=ACOL,width=2)
for i in range(6):
    a=math.radians(60*i+30); s.furo(cx+115+92*math.cos(a),yy+115+92*math.sin(a))
s.nota(700,790,'Quadrado/retangular: 4, 6 ou 8 parafusos.'); s.nota(700,816,'Circular: parafusos igualmente espaçados.'); s.nota(700,842,'Opção: nervuras entre o tubo e o flange.')
s.sec('Campos')
for k,t in (('1','Espessura do flange'),('2','Lado (ou diâmetro) do flange — padrão: tubo + 2 × aba'),('3','Aba: distância da face do tubo ao eixo do parafuso'),('','Parafuso: diâmetro e classe; quantidade (4/6/8 ou n no circular)'),('','Solda: perna do filete (padrão: espessura do tubo)'),('','Nervuras: nenhuma · nos cantos · no meio dos lados'),('','Opção de chapa de vedação (flange sem furo central)')): s.item(k,t)
s.gap(); s.sec('Verificações (construtivas)')
for t in ('Furo–borda e entre furos (NBR 8800)','Espaço para a chave entre o parafuso e a parede do tubo','Flange não mais fino que a parede do tubo','Filete mínimo para a espessura'): s.item('',t)
s.gap(); s.sec('Peças geradas'); s.item('','2 flanges com furos, parafusos, porcas e arruelas, nervuras; tubo cortado no ponto')
s.save('03_emenda_tubo_flange.png')

# 4 ─ Consolo
s=S('4/6','Consolo','Apoio de viga em pilar · chapas soldadas (assento + nervura) ou pedaço de perfil · comando HN_CONSOLO')
s.aco(180,150,260,930); s.d.line([196,150,196,930],fill=ACOL,width=2); s.d.line([244,150,244,930],fill=ACOL,width=2)
s.aco(290,330,1040,352); s.aco(290,548,1040,570); s.aco(290,352,1040,548); quebra(s,1040,330,570)
s.chapa(260,570,560,588); s.poli([(260,588),(540,588),(540,640),(260,800)])
for x in (380,470): s.paraf(x,548,588)
s.solda(262,820,'filetes no pilar')
s.cota(260,290,290,290,'1',(0,-36)); s.cota(260,860,560,860,'2',(0,8)); s.cota(590,570,590,588,'3',(32,-14)); s.cota(215-90,588,215-90,800,'4',(-34,-14)); s.cota(585,588,585,640,'5',(64,-2))
s.rot(90,110,'Vista lateral'); s.nota(620,640,'Com chapa de assento larga entram 2 nervuras.'); s.nota(620,666,'Variante "perfil": toco de perfil I/U soldado no pilar.')
s.nota(620,692,'Vale na mesa ou na alma do pilar e em pilar de tubo.')
s.sec('Campos')
for k,t in (('1','Folga entre a ponta da viga e o pilar (padrão 10 mm)'),('2','Comprimento do assento'),('3','Espessura da chapa de assento; largura (padrão: mesa da viga + 20)'),('4','Altura da nervura no pilar'),('5','Altura da nervura na ponta'),('','Nervuras: 1 ou 2, espessura'),('','Parafusos de fixação da viga: diâmetro, quantidade e gabarito; furo oblongo opcional'),('','Solução: chapas soldadas · toco de perfil')): s.item(k,t)
s.gap(); s.sec('Verificações (construtivas)')
for t in ('Assento cabe na face do pilar (mesa, alma entre mesas ou parede do tubo)','Furo–borda e entre furos (NBR 8800)','Nervura não mais fina que a alma da viga','Aviso de enrijecedor no pilar na altura do consolo (não cria sozinho)'): s.item('',t)
s.gap(); s.sec('Peças geradas'); s.item('','Chapa de assento, nervura(s), parafusos; furos na mesa inferior da viga; viga recortada na folga')
s.save('04_consolo.png')

# 5 ─ Tubo com chapa
s=S('5/6','Tubo com chapa de ponta','Contravento, escora ou diagonal em tubo · chapa encaixada em rasgo · comando HN_TUBOCHAPA')
s.aco(120,150,200,930); s.d.line([136,150,136,930],fill=ACOL,width=2); s.d.line([184,150,184,930],fill=ACOL,width=2)
s.poli([(200,380),(330,440),(330,620),(200,680)]); 
s.chapa(318,455,560,605)
s.aco(520,470,1040,590); quebra(s,1040,470,590); s.d.line([520,530,700,530],fill=CHL,width=3)
for x in (350,430):
    for yv in (490,570): s.furo(x,yv)
s.solda(205,750,'gusset soldado no apoio'); s.solda(560,470,'chapa soldada no tubo')
s.cota(520,640,700,640,'1',(0,8)); s.cota(318,420,560,420,'2',(0,-36)); s.cota(585-290,455,585-290,605,'3',(-34,-14)); s.cota(350,655+30,430,655+30,'4',(0,8))
s.rot(240,150,'Vista lateral (plano da chapa)'); s.rot(700,720,'Seção do tubo no rasgo')
cx=720; yy=760; s.aco(cx,yy,cx+150,yy+150); s.d.rectangle([cx+10,yy+10,cx+140,yy+140],fill='white',outline=ACOL,width=2); s.chapa(cx+69,yy-14,cx+81,yy+164)
s.nota(240,790,'Variante "sobreposta": tubo com a ponta fechada por chapa de'); s.nota(240,816,'topo e chapa de ligação soldada sobre ela (sem rasgo).'); s.nota(240,842,'O gusset usa a nossa chapa gusset atual.')
s.sec('Campos')
for k,t in (('1','Comprimento do rasgo (trecho soldado)'),('2','Comprimento da chapa de ponta'),('3','Largura e espessura da chapa de ponta'),('4','Parafusos: diâmetro, linhas × colunas, passo e bordas'),('','Solução: chapa no rasgo · chapa sobreposta com tampa'),('','Folga do rasgo (padrão: espessura + 2 mm)'),('','Gusset: mesmos campos da chapa gusset existente')): s.item(k,t)
s.gap(); s.sec('Verificações (construtivas)')
for t in ('Chapa cabe no tubo (largura ≥ tubo + bordas de solda)','Furo–borda e entre furos (NBR 8800)','Mínimo de 2 parafusos','Rasgo com comprimento mínimo de solda (4 × perna e 40 mm)','Ângulo da barra com o apoio (como no gusset atual)'): s.item('',t)
s.gap(); s.sec('Peças geradas'); s.item('','Chapa de ponta, gusset, parafusos; rasgo anotado no tubo (detalhe e lista)')
s.save('05_tubo_com_chapa.png')

# 6 ─ Inserto
s=S('6/6','Inserto — viga metálica em concreto','Chapa com barras de ancoragem embutida no pilar/viga/parede de concreto · comando HN_INSERTO')
s.d.rectangle([150,150,420,930],fill=CONC,outline=(150,140,120),width=2); s.nota(170,160,'CONCRETO')
s.chapa(420,330,440,690)
for yv in (370,450,570,650):
    s.d.line([420,yv,230,yv],fill=CHL,width=7); s.d.line([230,yv,230,yv+40],fill=CHL,width=7)
s.aco(470,400,1040,422); s.aco(470,598,1040,620); s.aco(470,422,1040,598); quebra(s,1040,400,620)
s.chapa(440,440,560,580)
for yv in (470,510,550): s.furo(520,yv)
s.solda(444,660,'chapa simples soldada no inserto')
s.cota(440,360,470,360,'1',(0,-36)); s.cota(470-90+10,330,470-90+10,690,'2',(-34,-14)); s.cota(420,720,230,720,'3',(0,8)); s.cota(585,440,585,580,'4',(32,-14)); s.cota(230-50,450,230-50,570,'5',(-34,-14))
s.rot(470,150,'Vista lateral'); s.rot(660,700,'Inserto — vista de frente')
cx=680; yy=740; s.chapa(cx,yy,cx+170,yy+210)
for dx in (40,130):
    for dy in (35,105,175): s.d.ellipse([cx+dx-8,yy+dy-8,cx+dx+8,yy+dy+8],fill=CHL)
s.chapa(cx+80,yy+45,cx+90,yy+165)
s.nota(870,780,'Variante: consolo (assento'); s.nota(870,806,'+ nervura) soldado no'); s.nota(870,832,'inserto, viga apoiada.')
s.sec('Campos')
for k,t in (('1','Folga entre a ponta da viga e o inserto (padrão 10 mm)'),('2','Chapa do inserto: altura, largura e espessura'),('3','Barras de ancoragem: diâmetro, comprimento reto e gancho'),('4','Chapa simples: altura, largura, espessura; parafusos (linhas × colunas)'),('5','Espaçamento das barras (quantidade em x e em y)'),('','Ancoragem: barra com gancho · pino com cabeça (stud) · barra reta soldada'),('','Apoio da viga: chapa simples na alma · consolo')): s.item(k,t)
s.gap(); s.sec('Verificações (construtivas)')
for t in ('Furo–borda e entre furos na chapa simples (NBR 8800)','Barras dentro da chapa com borda mínima; cobrimento ao fundo da peça de concreto','Chapa simples cabe entre as mesas da viga','Aviso fixo: ancoragem no concreto deve ser calculada à parte (o programa não calcula)'): s.item('',t)
s.gap(); s.sec('Peças geradas'); s.item('','Inserto (chapa + barras, marca própria para a obra civil), chapa simples, parafusos; furos na alma da viga')
s.save('06_inserto_concreto.png')
