import math, heapq
L={
1:dict(ss=(165,235),sv=(360,640),spd=225,
 desks=[(380,560),(380,250),(760,350),(1080,560),(1080,250)],
 bins=[(680,105),(1440,640),(738,105)],bench=[(950,70)],sign=[(520,430)]),
2:dict(ss=(165,235),sv=(330,600),spd=240,
 desks=[(400,520),(400,300),(780,400),(1120,540),(1120,300),(1300,590)],
 bins=[(680,105),(1280,420),(1440,640),(738,105)],bench=[(950,70)],sign=[(600,250),(950,470)]),
3:dict(ss=(165,235),sv=(560,470),spd=250,
 desks=[(360,470),(360,280),(700,590),(700,380),(1040,500),(1040,310),(1260,440)],
 bins=[(1440,640),(1150,600),(560,320)],bench=[(300,70),(500,70),(1000,70)],sign=[(540,230),(860,470),(880,250)]),
}
def boxes(c):
    b=[(150,690,600,90),(870,690,480,90),(90,726,44,44),(1464,726,44,44),(90,78,44,44),(1464,78,44,44)]
    for x,y in c['desks']: b+=[(x-60,y-32,120,64),(x-21,y-89,42,50)]
    for x,y in c['bins']: b.append((x-24,y-24,48,48))
    for x,y in c['bench']: b.append((x,y,200,38))
    for x,y in c['sign']: b.append((x-20,y-20,40,40))
    return b
def blocked(px,py,r,bx,door=True):
    if px<80+r or py<60+r or py>780-r: return True
    if px>1520-r and not(door and abs(py-420)<=90-r*.5): return True
    for x,y,w,h in bx:
        nx=min(max(px,x),x+w); ny=min(max(py,y),y+h)
        if (px-nx)**2+(py-ny)**2<r*r: return True
    return False
def path(c,r,door,step=6):
    bx=boxes(c); s=c['ss']
    sx,sy=round(s[0]/step),round(s[1]/step)
    dist={(sx,sy):0}; pq=[(0,sx,sy)]
    while pq:
        d,x,y=heapq.heappop(pq)
        if d>dist[(x,y)]: continue
        if x*step>=1530 and 330<=y*step<=510: return d*step
        for dx,dy in((1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1)):
            nx,ny=x+dx,y+dy
            if blocked(nx*step,ny*step,r,bx,door): continue
            nd=d+(1.414 if dx and dy else 1)
            if nd<dist.get((nx,ny),1e9): dist[(nx,ny)]=nd; heapq.heappush(pq,(nd,nx,ny))
    return None
# ---------------- chase simulation (Python port of the C# logic, for balance estimates only) ----------------
def waypoints(c,r=18,step=6):
    bx=boxes(c); s=c['ss']; sx,sy=round(s[0]/step),round(s[1]/step)
    dist={(sx,sy):0}; prev={}; pq=[(0,sx,sy)]; goal=None
    while pq:
        d,x,y=heapq.heappop(pq)
        if d>dist[(x,y)]: continue
        if x*step>=1530 and 330<=y*step<=510: goal=(x,y); break
        for dx,dy in((1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1)):
            nx,ny=x+dx,y+dy
            if blocked(nx*step,ny*step,r,bx,True): continue
            nd=d+(1.414 if dx and dy else 1)
            if nd<dist.get((nx,ny),1e9): dist[(nx,ny)]=nd; prev[(nx,ny)]=(x,y); heapq.heappush(pq,(nd,nx,ny))
    p=[goal]
    while p[-1] in prev: p.append(prev[p[-1]])
    return [(a*step,b*step) for a,b in reversed(p)]
def resolve(p,r,bx):
    for _ in range(3):
        for x,y,w,h in bx:
            nx=min(max(p[0],x),x+w); ny=min(max(p[1],y),y+h)
            dx,dy=p[0]-nx,p[1]-ny; d2=dx*dx+dy*dy
            if d2>=r*r: continue
            if d2>1e-6:
                d=math.sqrt(d2); k=(r-d)/d; p[0]+=dx*k; p[1]+=dy*k
            else:
                l=p[0]-x; rr=x+w-p[0]; b=p[1]-y; t=y+h-p[1]; m=min(l,rr,b,t)
                if m==l:p[0]=x-r
                elif m==rr:p[0]=x+w+r
                elif m==b:p[1]=y-r
                else:p[1]=y+h+r
    p[0]=max(p[0],80+21); p[0]=min(p[0],1520-21); p[1]=min(max(p[1],60+21),780-21)
def sim(c,sprint_policy):
    bx=boxes(c); wp=waypoints(c); st=list(map(float,c['ss'])); sv=list(map(float,c['sv']))
    dt=1/60; t=0; stam=100; exh=False; delay=1.0; stuck=0; side=0; sign=1; i=1; mind=1e9
    while t<60:
        t+=dt
        # student follows path
        spr=sprint_policy(st,sv,stam,exh)
        if exh and stam>=25: exh=False
        sprint=spr and not exh and stam>0
        if sprint:
            stam-=30*dt
            if stam<=0: stam=0; exh=True; sprint=False
        else: stam=min(100,stam+18*dt)
        sp=330 if sprint else 210
        mv=sp*dt
        while mv>0 and i<len(wp):
            dx,dy=wp[i][0]-st[0],wp[i][1]-st[1]; d=math.hypot(dx,dy)
            if d<=mv: st[0],st[1]=wp[i]; mv-=d; i+=1
            else: st[0]+=dx/d*mv; st[1]+=dy/d*mv; mv=0
        if st[0]>=1530 and 330<=st[1]<=510: return ("WIN",round(t,1),round(mind))
        # supervisor
        if delay>0: delay-=dt
        else:
            dx,dy=st[0]-sv[0],st[1]-sv[1]; dist=math.hypot(dx,dy); dx/=dist; dy/=dist
            if side>0:
                side-=dt; px,py=-dy*sign,dx*sign; mx,my=px+dx*.35,py+dy*.35; ml=math.hypot(mx,my); dx,dy=mx/ml,my/ml
            speed=c['spd']+(25 if dist>350 else 0); b4=sv[:]
            sv[0]+=dx*speed*dt; sv[1]+=dy*speed*dt; resolve(sv,21,bx)
            moved=math.hypot(sv[0]-b4[0],sv[1]-b4[1])
            if moved<speed*dt*.4 and side<=0:
                stuck+=dt
                if stuck>.25: stuck=0; side=.6; sign=1 if (420-sv[1])*dx>=0 else -1
            elif moved>=speed*dt*.4: stuck=0
        d=math.hypot(st[0]-sv[0],st[1]-sv[1]); mind=min(mind,d)
        if d<(18+21)*.85: return ("CAUGHT",round(t,1),round(mind))
    return ("TIMEOUT",t,mind)
