import math,sys
from lvl_lib import *
def clearance(c):
    bx=boxes(c); lo=0
    for r in range(18,60):
        if path(c,r,True,step=6) is None: break
        lo=r
    return lo
def mingap(c):
    # smallest free distance between any two obstacle boxes (non-overlapping), ignoring pairs far apart
    bx=boxes(c); m=1e9
    for i,a in enumerate(bx):
        for b in bx[i+1:]:
            dx=max(b[0]-(a[0]+a[2]),a[0]-(b[0]+b[2]),0); dy=max(b[1]-(a[1]+a[3]),a[1]-(b[1]+b[3]),0)
            d=math.hypot(dx,dy)
            if 0<d<m and d<120: m=d
    # walls
    return round(m,1)
def evaluate(c,name=""):
    bx=boxes(c)
    ok=(not blocked(*c['ss'],18,bx)) and (not blocked(*c['sv'],21,bx,False))
    mat=(1410,330,110,180)
    hit=[b for b in bx if not(b[0]+b[2]<=mat[0] or b[0]>=mat[0]+mat[2] or b[1]+b[3]<=mat[1] or b[1]>=mat[1]+mat[3])]
    print(name,"starts free:",ok,"| mat clear:",not hit,"| path r18:",path(c,18,True),"| r21:",path(c,21,True)," | max clearance radius:",clearance(c),"| min box gap:",mingap(c))
    for pn,f in pol.items(): print("   ",pn,"->",sim(c,f))
pol={"never sprint":lambda s,v,st,e:False,
     "always sprint":lambda s,v,st,e:True,
     "sprint when sup<250":lambda s,v,st,e:math.hypot(s[0]-v[0],s[1]-v[1])<250,
     "sprint when sup<180":lambda s,v,st,e:math.hypot(s[0]-v[0],s[1]-v[1])<180}
if __name__=="__main__":
    for n in (1,2,3): evaluate(L[n],"L%d"%n)
