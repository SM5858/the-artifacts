import bpy, numpy as np, sys
S=sys.argv[sys.argv.index("--")+1]
img=bpy.data.images.load(S+"/map/campus.png"); w,h=img.size
px=np.array(img.pixels[:],dtype=np.float32).reshape(h,w,4)
r,g,b=px[:,:,0],px[:,:,1],px[:,:,2]
blue=(b>=g-0.01)&(b-r>0.1)
green=(g>b+0.04)&(g>r+0.1)
def dil(m,n):
    m=m.copy()
    for _ in range(n):
        t=m.copy(); t[1:]|=m[:-1]; t[:-1]|=m[1:]; t[:,1:]|=m[:,:-1]; t[:,:-1]|=m[:,1:]; m=t
    return m
def ero(m,n): return ~dil(~m,n)
fill=dil(ero(dil(blue,12),12),2)&~green
# Paving: the campus's beige inside the campus, the map's light grey outside (rows are bottom-up).
k=w/420.0
yy,xx=np.mgrid[0:h,0:w]
ux=300+xx/k; uy=200+(h-1-yy)/k
inside=(ux>375)&(ux<650)&(uy>278)&(uy<812)
pave=np.where(inside[...,None],np.array([0.95,0.86,0.71],np.float32),np.array([0.94,0.94,0.9],np.float32))
px[:,:,:3]=np.where(fill[...,None],pave,px[:,:,:3])
# Labels off [DECIDED 2026-11-28 by the student]: College Walk and Sundial (on paving) get the paving's own colour,
# the dark Sundial dot is mended by carrying the balustrade's lines across it, South Field West/East (on grass) become grass.
def area(x0,y0,x1,y1): return (ux>x0)&(ux<x1)&(uy>y0)&(uy<y1)
lum=(r+g+b)/3
for x0,y0,x1,y1 in ((492,624.5,532,633),(501,651.5,525,659)):
    a=area(x0,y0,x1,y1); ink=dil(a&(lum<0.6),2)&a
    px[:,:,:3]=np.where(ink[...,None],np.median(px[a&~ink][:,:3],axis=0),px[:,:,:3])
dot=area(508.5,644.5,516.5,652.8)
ys,xs=np.nonzero(dot); left=xs.min()-3
for yy0 in np.unique(ys):
    row=xs[ys==yy0]; px[yy0,row.min():row.max()+1,:3]=px[yy0,left,:3]
fieldtext=np.zeros((h,w),bool)
for x0,y0,x1,y1 in ((472,681,493,705),(531,681,553,705)):
    a=area(x0,y0,x1,y1); fieldtext|=dil(a&(lum<0.4),2)&a
# Grass: value noise at three scales, light mowing stripes, fine grain.
rng=np.random.default_rng(7)
def box(a,s):
    c=np.cumsum(np.pad(a,((s,s),(0,0)),mode='edge'),0); a=(c[2*s:]-c[:-2*s])/(2*s)
    c=np.cumsum(np.pad(a,((0,0),(s,s)),mode='edge'),1); return (c[:,2*s:]-c[:,:-2*s])/(2*s)
def noise(s):
    g0=rng.random((h//s+2,w//s+2)).astype(np.float32)
    up=np.kron(g0,np.ones((s,s),np.float32))[:h,:w]
    return box(up,max(1,s//2))
n=0.5*noise(160)+0.3*noise(40)+0.2*noise(8)
n=(n-n.min())/(n.max()-n.min())
grain=rng.random((h,w)).astype(np.float32)
stripes=0.5+0.5*np.sign(np.sin(xx/k*2*np.pi/12.0))
t=np.clip(0.65*n+0.2*grain+0.15*stripes,0,1)[...,None]
dark=np.array([0.24,0.42,0.14],np.float32); light=np.array([0.42,0.62,0.24],np.float32)
grass=dark+(light-dark)*t
gm=dil(green,1)&~fill&~((r<0.3)&(g<0.3)&(b<0.3))|fieldtext
px[:,:,:3]=np.where(gm[...,None],grass,px[:,:,:3])
# Low Plaza: the map's faint square-in-square pattern laid in red brick on pale stone, as on the plaza
# [DECIDED 2026-11-28, after the student's photo of College Walk from Low Library].
plaza=(ux>486.5)&(ux<538)&(uy>579.3)&(uy<601.8)
lum=(r+g+b)/3
lines=dil(plaza&(lum<0.89),1)&plaza
px[:,:,:3]=np.where(plaza[...,None],np.array([0.8,0.78,0.74],np.float32),px[:,:,:3])
px[:,:,:3]=np.where(lines[...,None],np.array([0.6,0.25,0.18],np.float32),px[:,:,:3])
img.pixels=px.ravel()
img.filepath_raw=S+"/map/ground.png"; img.file_format='PNG'; img.save()
print("done", fill.mean(), gm.mean())
