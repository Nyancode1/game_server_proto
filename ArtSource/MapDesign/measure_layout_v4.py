# Arena v4 layout + measurements against the movement rules. Boxes: (name, cx, cz, sx, sz, height, zone)
import math, heapq, random, json
H=24; IN=23.5; R=.42; STEP=.5; JUMP=1.85
B=[]
def box(n,x,z,sx,sz,h,zone): B.append((n,x,z,sx,sz,h,zone))
for s in (1,-1):
    box('Base balcony',0,21.5*s,12,4,.9,'base'); box('Base stair',0,18.75*s,4,1.5,.45,'base')
    for x in (-6,6): box('Base half wall',x,16.5*s,4,1,1.4,'base')
    for x in (-14,14): box('Base side wall',x,19*s,1,5,2.6,'base')
    for x in (-5,5): box('Mid half wall',x,7*s,3,1,1.4,'center')
    box('Container',-18.5,6*s,6,2.4,2.6,'yard'); box('Container',-12.5,10.5*s,2.4,6,2.6,'yard'); box('Container',-18.5,12.5*s,6,2.4,2.6,'yard')
    box('Crate',-18.5,9.25*s,1.4,1.4,1.4,'yard')
    box('Fountain rim',17,3*s,6,.8,1.0,'plaza')
    box('Lamp post',13,10*s,.8,.8,4,'plaza'); box('Bench',20,11.5*s,3,1,.45,'plaza')
for x in (14.4,19.6): box('Fountain rim',x,0,.8,5.2,1.0,'plaza')
box('Fountain statue',17,0,1.4,1.4,3,'plaza')
box('Bridge',0,0,18,4,2.4,'center')
box('Crate step',-11,0,2,2.4,.45,'yard'); box('Crate step',-13,0,2,2.4,.9,'yard'); box('Lookout deck',-17,0,6,4,1.35,'yard')
RAMPS=[(0,-9,-2,4,2.4),(0,9,2,4,2.4)]
SPAWN={'A':(0,-21.5,.9),'B':(0,21.5,.9)}
def zone_of(x,z):
    if abs(z)>15: return 'base'
    return 'yard' if x<-9 else 'plaza' if x>9 else 'center'
def top_at(x,z):
    t=0
    for n,cx,cz,sx,sz,h,_ in B:
        if abs(x-cx)<=sx/2 and abs(z-cz)<=sz/2: t=max(t,h)
    for rx,z0,z1,w,h in RAMPS:
        if abs(x-rx)<=w/2 and min(z0,z1)<=z<=max(z0,z1): t=max(t,h*(z-z0)/(z1-z0))
    return t
def blocked(x,z):   # centre position impossible for a standing player (inside something too tall to stand next to)
    if abs(x)>IN-R or abs(z)>IN-R: return True
    return False
# --- grid walk graph (0.5 m), edges allowed by height change (walk <=0.5, jump-up <=1.85, drop any)
G=.5; N=int(2*IN/G)
def cell(i,j): return (-IN+G/2+i*G, -IN+G/2+j*G)
def clear_radius(x,z,h):  # player circle at feet height h doesn't overlap anything taller than h+STEP... approximate via 8 samples
    for a in range(8):
        px,pz=x+R*math.cos(a*math.pi/4),z+R*math.sin(a*math.pi/4)
        if abs(px)>IN or abs(pz)>IN or top_at(px,pz)>h+JUMP: return False
    return True
H_=[[top_at(*cell(i,j)) for j in range(N)] for i in range(N)]
ok=[[clear_radius(*cell(i,j),H_[i][j]) for j in range(N)] for i in range(N)]
def neighbours(i,j,mode):
    for di,dj in ((1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1)):
        a,b=i+di,j+dj
        if 0<=a<N and 0<=b<N and ok[a][b]:
            up=H_[a][b]-H_[i][j]
            lim=STEP if mode=='walk' else JUMP
            if up<=lim+1e-6: yield a,b,math.hypot(di,dj)*G*(1 if up<=STEP+1e-6 else 1.15)
def dijkstra(src,mode='jump'):
    d={src:0};q=[(0,src)]
    while q:
        c,u=heapq.heappop(q)
        if c>d[u]:continue
        for a,b,w in neighbours(*u,mode):
            if c+w<d.get((a,b),1e9): d[(a,b)]=c+w; heapq.heappush(q,(c+w,(a,b)))
    return d
def idx(x,z): return (int((x+IN)/G), int((z+IN)/G))
dA=dijkstra(idx(0,-21.5))
dAw=dijkstra(idx(0,-21.5),'walk')
SPEED=8.0
def t(p,d=dA): v=d.get(idx(*p)); return None if v is None else round(v/SPEED,2)
targets={'yard entrance (-11,-15.5)':(-11,-15.5),'lookout deck (-17,0)':(-17,0),'bridge top (0,0)':(0,0),'plaza fountain edge (12,0)':(12,0),'yard far side (-20,9)':(-20,9),'enemy spawn (0,21.5)':(0,21.5)}
report={'travel_seconds_from_A_spawn':{k:t(v) for k,v in targets.items()},
        'walk_only_reachable(no jumping)':{k:(dAw.get(idx(*v)) is not None) for k,v in targets.items()}}
unreach=[cell(i,j) for i in range(N) for j in range(N) if ok[i][j] and (i,j) not in dA and H_[i][j]<2.5]
report['unreachable_open_cells']=len(unreach)
# --- sightlines at throw height: segment from (p,1.35+h) to (q,1.05+h2) blocked if passes through a solid taller than ray height
def los(p,q):
    hp=top_at(*p)+1.35; hq=top_at(*q)+1.05
    n=int(math.dist(p,q)/.25)+1
    for k in range(1,n):
        f=k/n; x=p[0]+(q[0]-p[0])*f; z=p[1]+(q[1]-p[1])*f; y=hp+(hq-hp)*f
        if top_at(x,z)>=y: return False
    return True
random.seed(3)
def sample(zone,k=500):
    pts=[]
    while len(pts)<k:
        x,z=random.uniform(-IN+1,IN-1),random.uniform(-IN+1,IN-1)
        i,j=idx(x,z)
        if zone_of(x,z)==zone and ok[i][j] and (i,j) in dA: pts.append((x,z))
    return pts
zones={}
for zn in ('yard','center','plaza','base'):
    pts=sample(zn,260); vis=[]
    for _ in range(1500):
        p,q=random.sample(pts,2)
        if los(p,q): vis.append(math.dist(p,q))
    vis.sort()
    # cover: fraction of spots within one dodge (6.4 m) ... and within 3.2 m of a cover >=1.4 m tall
    covers=[b for b in B if b[5]>=1.4]
    def near_cover(p,r):
        return any(max(abs(p[0]-c[1])-c[3]/2,0)**2+max(abs(p[1]-c[2])-c[4]/2,0)**2<=r*r for c in covers)
    zones[zn]={'visible_pair_pct':round(100*len(vis)/1500),
               'median_sightline_m':round(vis[len(vis)//2],1) if vis else 0,
               'p90_sightline_m':round(vis[int(len(vis)*.9)],1) if vis else 0,
               'pct_within_3.2m_of_cover':round(100*sum(near_cover(p,3.2) for p in pts)/len(pts)),
               'pct_within_6.4m_of_cover':round(100*sum(near_cover(p,6.4) for p in pts)/len(pts))}
report['zones']=zones
# narrowest alleys in the yard: min gap between solid (>=2 m tall) boxes / boundary that players can still pass
solids=[b for b in B if b[5]>STEP]
def gap(a,b):
    dx=max(abs(a[1]-b[1])-(a[3]+b[3])/2,0); dz=max(abs(a[2]-b[2])-(a[4]+b[4])/2,0)
    return math.hypot(dx,dz)
gaps=sorted((round(gap(a,b),2),a[0],b[0]) for i,a in enumerate(solids) for b in solids[i+1:] if 0<gap(a,b)<3.5)
report['narrow_gaps_under_3.5m']=gaps[:12]
report['tight_gaps_player_cannot_pass(<0.84m)']=[g for g in gaps if g[0]<.84]
spawnA=[(x/2,-21.5+z/2) for x in range(-10,11) for z in range(-3,4)]
spawnB=[(x,-z) for x,z in spawnA]
report['spawn_to_spawn_visible_pairs']=sum(los(a,b) for a in spawnA[::3] for b in spawnB[::3])
json.dump({'boxes':B,'ramps':RAMPS},open(S_OUT:='layout_v4.json','w'))
print(json.dumps(report,ensure_ascii=False,indent=1))
